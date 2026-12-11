import { HttpException } from '@nestjs/common';
import { describe, expect, it, vi } from 'vitest';
import { ContactsService, normalizeLabels } from './contacts.service';

// Test Kontak Tahap 3 v2 dengan Prisma palsu in-memory.
function makeWorld() {
  const contacts: Record<string, unknown>[] = [];
  const labels: Record<string, unknown>[] = [];
  let seq = 0;
  const withRelations = (c: Record<string, unknown>) => ({
    ...c,
    labels: labels.filter((l) => l.contactId === c.id),
    _count: { conversations: 0, deals: 0 },
    conversations: [],
    deals: [],
  });
  const prisma = {
    contact: {
      count: vi.fn(async () => contacts.length),
      findMany: vi.fn(async ({ where }: never) => {
        const w = where as { labels?: { some: { label: { equals: string } } } };
        return contacts
          .filter(
            (c) =>
              !w.labels ||
              labels.some(
                (l) =>
                  l.contactId === c.id &&
                  String(l.label).toLowerCase() ===
                    w.labels!.some.label.equals.toLowerCase(),
              ),
          )
          .map(withRelations);
      }),
      findUnique: vi.fn(async ({ where }: never) => {
        const w = where as { id?: string; phoneNumber?: string };
        const found = contacts.find(
          (c) => c.id === w.id || c.phoneNumber === w.phoneNumber,
        );
        return found ? withRelations(found) : null;
      }),
      create: vi.fn(async ({ data }: never) => {
        const d = data as Record<string, unknown> & {
          labels: { create: { label: string }[] };
        };
        const contact = {
          id: `contact-${++seq}`,
          phoneNumber: d.phoneNumber,
          name: d.name,
          source: d.source,
          optInBroadcast: d.optInBroadcast,
          lastSeenAt: null,
          createdAt: new Date(),
          updatedAt: new Date(),
        };
        contacts.push(contact);
        for (const l of d.labels.create) {
          labels.push({
            id: `label-${++seq}`,
            contactId: contact.id,
            label: l.label,
            createdAt: new Date(),
          });
        }
        return contact;
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const c = contacts.find(
          (x) => x.id === (where as { id: string }).id,
        )!;
        Object.assign(c, data);
        return c;
      }),
      delete: vi.fn(async ({ where }: never) => {
        const i = contacts.findIndex(
          (x) => x.id === (where as { id: string }).id,
        );
        return contacts.splice(i, 1)[0];
      }),
    },
    contactLabel: {
      deleteMany: vi.fn(async ({ where }: never) => {
        const id = (where as { contactId: string }).contactId;
        for (let i = labels.length - 1; i >= 0; i--) {
          if (labels[i].contactId === id) labels.splice(i, 1);
        }
        return { count: 0 };
      }),
      createMany: vi.fn(async ({ data }: never) => {
        for (const d of data as Record<string, unknown>[]) {
          labels.push({ id: `label-${++seq}`, createdAt: new Date(), ...d });
        }
        return { count: (data as unknown[]).length };
      }),
    },
    $transaction: vi.fn(async (fn: (tx: unknown) => Promise<unknown>) =>
      fn(prisma),
    ),
  };
  return { prisma, contacts, labels };
}

describe('ContactsService Tahap 3 v2', () => {
  it('buat kontak: nomor dinormalisasi, label didedupe tanpa huruf besar-kecil', async () => {
    const { prisma } = makeWorld();
    const service = new ContactsService(prisma as never);
    const contact = await service.create({
      phoneNumber: '+62 812-3456-7890',
      name: ' Budi ',
      labels: ['VIP', 'vip', ' langganan ', ''],
    });
    expect(contact.phoneNumber).toBe('6281234567890');
    expect(contact.name).toBe('Budi');
    expect(contact.labels).toEqual(['VIP', 'langganan']);
  });

  it('nomor duplikat ditolak 409 walau formatnya beda', async () => {
    const { prisma } = makeWorld();
    const service = new ContactsService(prisma as never);
    await service.create({ phoneNumber: '081234567890' });
    await expect(
      service.create({ phoneNumber: '+6281234567890' }),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('daftar bisa disaring per label tanpa huruf besar-kecil', async () => {
    const { prisma } = makeWorld();
    const service = new ContactsService(prisma as never);
    await service.create({ phoneNumber: '081200000001', labels: ['VIP'] });
    await service.create({ phoneNumber: '081200000002', labels: ['baru'] });
    const result = await service.list({ label: 'vip' });
    expect(result.items).toHaveLength(1);
    expect(result.items[0].labels).toEqual(['VIP']);
  });

  it('ubah kontak: labels replace-all, labels null tidak diubah', async () => {
    const { prisma } = makeWorld();
    const service = new ContactsService(prisma as never);
    const created = await service.create({
      phoneNumber: '081234567890',
      labels: ['vip'],
    });
    const renamed = await service.update(created.id, {
      name: 'Budi Baru',
      labels: null,
    });
    expect(renamed.labels).toEqual(['vip']);
    const relabeled = await service.update(created.id, {
      labels: ['komplain'],
    });
    expect(relabeled.labels).toEqual(['komplain']);
    expect(relabeled.name).toBe('Budi Baru');
  });

  it('detail/hapus kontak tak dikenal 404', async () => {
    const { prisma } = makeWorld();
    const service = new ContactsService(prisma as never);
    await expect(service.getDetail('tidak-ada')).rejects.toBeInstanceOf(
      HttpException,
    );
    await expect(service.remove('tidak-ada')).rejects.toMatchObject({
      status: 404,
    });
  });

  it('normalizeLabels membuang kosong dan duplikat', () => {
    expect(normalizeLabels([' A ', 'a', '', 'B'])).toEqual(['A', 'B']);
    expect(normalizeLabels(undefined)).toEqual([]);
  });
});
