import { describe, expect, it, vi } from 'vitest';
import { BookingsService } from '../bookings/bookings.service';
import { CatalogService } from '../catalog/catalog.service';
import { OrdersService } from './orders.service';

// Test Katalog, Order & Booking Tahap 4 v2 dengan Prisma palsu
// in-memory: item habis ditolak 409, total order dihitung server,
// booking bentrok ditolak 409 dan slot bebas lagi setelah batal.
function makeWorld() {
  const contact = {
    id: 'contact-1',
    name: 'Budi',
    phoneNumber: '6281234567890',
  };
  const items: Record<string, unknown>[] = [
    {
      id: 'item-1',
      name: 'Kaos Polos',
      description: null,
      category: 'fashion',
      price: 50000,
      isAvailable: true,
      createdAt: new Date(),
      updatedAt: new Date(),
    },
    {
      id: 'item-2',
      name: 'Topi',
      description: null,
      category: 'fashion',
      price: 30000,
      isAvailable: false,
      createdAt: new Date(),
      updatedAt: new Date(),
    },
  ];
  const orders: Record<string, unknown>[] = [];
  const bookings: Record<string, unknown>[] = [];
  let seq = 0;
  const orderWith = (o: Record<string, unknown>) => ({
    ...o,
    contact,
  });
  const bookingWith = (b: Record<string, unknown>) => ({
    ...b,
    contact,
    catalogItem: items.find((i) => i.id === b.catalogItemId) ?? null,
  });
  const prisma = {
    contact: {
      findUnique: vi.fn(async ({ where }: never) =>
        (where as { id: string }).id === contact.id ? contact : null,
      ),
    },
    conversation: { findUnique: vi.fn(async () => null) },
    deal: { findUnique: vi.fn(async () => null) },
    catalogItem: {
      count: vi.fn(async () => items.length),
      findMany: vi.fn(async ({ where }: never) => {
        const w = where as {
          id?: { in: string[] };
          isAvailable?: boolean;
        };
        return items.filter(
          (i) =>
            (!w.id || w.id.in.includes(String(i.id))) &&
            (w.isAvailable === undefined || i.isAvailable === w.isAvailable),
        );
      }),
      findUnique: vi.fn(async ({ where }: never) =>
        items.find((i) => i.id === (where as { id: string }).id) ?? null,
      ),
      create: vi.fn(async ({ data }: never) => {
        const item = {
          id: `item-new-${++seq}`,
          createdAt: new Date(),
          updatedAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        items.push(item);
        return item;
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const item = items.find(
          (i) => i.id === (where as { id: string }).id,
        )!;
        Object.assign(item, data);
        return item;
      }),
      delete: vi.fn(async ({ where }: never) => {
        const i = items.findIndex(
          (x) => x.id === (where as { id: string }).id,
        );
        return items.splice(i, 1)[0];
      }),
    },
    order: {
      count: vi.fn(async () => orders.length),
      findMany: vi.fn(async () => orders.map(orderWith)),
      findUnique: vi.fn(async ({ where }: never) => {
        const o = orders.find((x) => x.id === (where as { id: string }).id);
        return o ? orderWith(o) : null;
      }),
      create: vi.fn(async ({ data }: never) => {
        const d = data as Record<string, unknown> & {
          items: { create: Record<string, unknown>[] };
        };
        const order = {
          id: `order-${++seq}`,
          status: 'Created',
          createdAt: new Date(),
          updatedAt: new Date(),
          ...d,
          items: d.items.create.map((line) => ({
            id: `line-${++seq}`,
            ...line,
          })),
        };
        orders.push(order);
        return orderWith(order);
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const o = orders.find((x) => x.id === (where as { id: string }).id)!;
        Object.assign(o, data);
        return orderWith(o);
      }),
    },
    booking: {
      count: vi.fn(async () => bookings.length),
      findMany: vi.fn(async () => bookings.map(bookingWith)),
      findUnique: vi.fn(async ({ where }: never) => {
        const b = bookings.find(
          (x) => x.id === (where as { id: string }).id,
        );
        return b ? bookingWith(b) : null;
      }),
      findFirst: vi.fn(async ({ where }: never) => {
        const w = where as {
          resource: { equals: string };
          startAt: { lt: Date };
          endAt: { gt: Date };
        };
        return (
          bookings.find(
            (b) =>
              String(b.resource).toLowerCase() ===
                w.resource.equals.toLowerCase() &&
              b.status !== 'Cancelled' &&
              (b.startAt as Date) < w.startAt.lt &&
              (b.endAt as Date) > w.endAt.gt,
          ) ?? null
        );
      }),
      create: vi.fn(async ({ data }: never) => {
        const booking = {
          id: `booking-${++seq}`,
          status: 'Booked',
          createdAt: new Date(),
          updatedAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        bookings.push(booking);
        return bookingWith(booking);
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const b = bookings.find(
          (x) => x.id === (where as { id: string }).id,
        )!;
        Object.assign(b, data);
        return bookingWith(b);
      }),
    },
    $transaction: vi.fn(async (fn: (tx: unknown) => Promise<unknown>) =>
      fn(prisma),
    ),
  };
  return { prisma, items, orders, bookings };
}

describe('Katalog, Order & Booking Tahap 4 v2', () => {
  it('katalog availableOnly hanya yang tersedia', async () => {
    const { prisma } = makeWorld();
    const catalog = new CatalogService(prisma as never);
    const result = await catalog.list({ availableOnly: true });
    expect(result.items.map((i) => i.name)).toEqual(['Kaos Polos']);
  });

  it('total order dihitung server dari harga katalog, item sama digabung', async () => {
    const { prisma } = makeWorld();
    const orders = new OrdersService(prisma as never);
    const order = await orders.create({
      contactId: 'contact-1',
      items: [
        { catalogItemId: 'item-1', quantity: 2 },
        { catalogItemId: 'item-1', quantity: 1 },
      ],
    });
    expect(order.total).toBe(150000);
    expect(order.items).toHaveLength(1);
    expect(order.items[0].quantity).toBe(3);
    expect(order.items[0].name).toBe('Kaos Polos');
  });

  it('order berisi item habis ditolak 409', async () => {
    const { prisma } = makeWorld();
    const orders = new OrdersService(prisma as never);
    await expect(
      orders.create({
        contactId: 'contact-1',
        items: [{ catalogItemId: 'item-2', quantity: 1 }],
      }),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('order Paid tidak bisa dibatalkan', async () => {
    const { prisma, orders: rows } = makeWorld();
    const orders = new OrdersService(prisma as never);
    const order = await orders.create({
      contactId: 'contact-1',
      items: [{ catalogItemId: 'item-1', quantity: 1 }],
    });
    rows[0].status = 'Paid';
    await expect(orders.cancel(order.id)).rejects.toMatchObject({
      status: 409,
    });
  });

  it('booking bentrok ditolak 409, resource lain boleh, batal membebaskan slot', async () => {
    const { prisma } = makeWorld();
    const bookings = new BookingsService(prisma as never);
    const first = await bookings.create({
      contactId: 'contact-1',
      resource: 'Lapangan 1',
      startAt: '2026-12-13T10:00:00+07:00',
      endAt: '2026-12-13T11:00:00+07:00',
    });
    await expect(
      bookings.create({
        contactId: 'contact-1',
        resource: 'lapangan 1',
        startAt: '2026-12-13T10:30:00+07:00',
        endAt: '2026-12-13T11:30:00+07:00',
      }),
    ).rejects.toMatchObject({ status: 409 });
    const other = await bookings.create({
      contactId: 'contact-1',
      resource: 'Lapangan 2',
      startAt: '2026-12-13T10:30:00+07:00',
      endAt: '2026-12-13T11:30:00+07:00',
    });
    expect(other.resource).toBe('Lapangan 2');
    await bookings.cancel(first.id);
    const rebooked = await bookings.create({
      contactId: 'contact-1',
      resource: 'Lapangan 1',
      startAt: '2026-12-13T10:00:00+07:00',
      endAt: '2026-12-13T11:00:00+07:00',
    });
    expect(rebooked.status).toBe('Booked');
  });

  it('booking selesai sebelum mulai ditolak 400', async () => {
    const { prisma } = makeWorld();
    const bookings = new BookingsService(prisma as never);
    await expect(
      bookings.create({
        contactId: 'contact-1',
        resource: 'Lapangan 1',
        startAt: '2026-12-13T11:00:00+07:00',
        endAt: '2026-12-13T10:00:00+07:00',
      }),
    ).rejects.toMatchObject({ status: 400 });
  });
});
