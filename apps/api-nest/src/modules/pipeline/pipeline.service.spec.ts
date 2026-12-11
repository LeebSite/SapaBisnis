import { describe, expect, it, vi } from 'vitest';
import { PipelineService } from './pipeline.service';

// Test Pipeline Tahap 3 v2 dengan Prisma palsu in-memory: tahap
// Lead-Order-Lunas-Terkirim, kartu deal pindah tahap tercatat.
function makeWorld() {
  const contact = {
    id: 'contact-1',
    name: 'Budi',
    phoneNumber: '6281234567890',
  };
  const stages: Record<string, unknown>[] = [
    'Lead',
    'Order',
    'Lunas',
    'Terkirim',
  ].map((name, i) => ({
    id: `stage-${i}`,
    name,
    sortOrder: i,
    createdAt: new Date(),
    updatedAt: new Date(),
  }));
  const deals: Record<string, unknown>[] = [];
  const history: Record<string, unknown>[] = [];
  let seq = 0;
  const dealWith = (d: Record<string, unknown>) => ({
    ...d,
    contact,
    pipelineStage: stages.find((s) => s.id === d.pipelineStageId),
    history: history
      .filter((h) => h.dealId === d.id)
      .map((h) => ({ ...h, movedBy: { fullName: 'Agent A' } })),
  });
  const prisma = {
    contact: {
      findUnique: vi.fn(async ({ where }: never) =>
        (where as { id: string }).id === contact.id ? contact : null,
      ),
    },
    pipelineStage: {
      findMany: vi.fn(async (args?: never) => {
        const a = (args ?? {}) as { select?: unknown; include?: unknown };
        const sorted = [...stages].sort(
          (x, y) => Number(x.sortOrder) - Number(y.sortOrder),
        );
        if (a.select) return sorted.map((s) => ({ id: s.id }));
        return sorted.map((s) => ({
          ...s,
          deals: deals
            .filter((d) => d.pipelineStageId === s.id)
            .sort((x, y) => Number(x.position) - Number(y.position))
            .map(dealWith),
        }));
      }),
      findFirst: vi.fn(async () =>
        [...stages].sort(
          (x, y) => Number(y.sortOrder) - Number(x.sortOrder),
        )[0] ?? null,
      ),
      findUnique: vi.fn(async ({ where }: never) => {
        const s = stages.find((x) => x.id === (where as { id: string }).id);
        return s
          ? {
              ...s,
              _count: {
                deals: deals.filter((d) => d.pipelineStageId === s.id).length,
              },
            }
          : null;
      }),
      create: vi.fn(async ({ data }: never) => {
        const stage = {
          id: `stage-new-${++seq}`,
          createdAt: new Date(),
          updatedAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        stages.push(stage);
        return stage;
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const s = stages.find((x) => x.id === (where as { id: string }).id)!;
        Object.assign(s, data);
        return s;
      }),
      delete: vi.fn(async ({ where }: never) => {
        const i = stages.findIndex(
          (x) => x.id === (where as { id: string }).id,
        );
        return stages.splice(i, 1)[0];
      }),
    },
    deal: {
      findFirst: vi.fn(async ({ where }: never) => {
        const stageId = (where as { pipelineStageId: string })
          .pipelineStageId;
        return (
          deals
            .filter((d) => d.pipelineStageId === stageId)
            .sort((x, y) => Number(y.position) - Number(x.position))[0] ??
          null
        );
      }),
      findUnique: vi.fn(async ({ where }: never) => {
        const d = deals.find((x) => x.id === (where as { id: string }).id);
        return d ? dealWith(d) : null;
      }),
      create: vi.fn(async ({ data }: never) => {
        const deal = {
          id: `deal-${++seq}`,
          createdAt: new Date(),
          updatedAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        deals.push(deal);
        return deal;
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const d = deals.find((x) => x.id === (where as { id: string }).id)!;
        Object.assign(d, data);
        return d;
      }),
      delete: vi.fn(async ({ where }: never) => {
        const i = deals.findIndex(
          (x) => x.id === (where as { id: string }).id,
        );
        return deals.splice(i, 1)[0];
      }),
    },
    dealStageHistory: {
      create: vi.fn(async ({ data }: never) => {
        const row = {
          id: `history-${++seq}`,
          createdAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        history.push(row);
        return row;
      }),
    },
    $transaction: vi.fn(async (arg: unknown) =>
      Array.isArray(arg)
        ? Promise.all(arg)
        : (arg as (tx: unknown) => Promise<unknown>)(prisma),
    ),
  };
  return { prisma, stages, deals, history };
}

describe('PipelineService Tahap 3 v2', () => {
  it('buat kartu: posisi paling bawah + riwayat awal tercatat', async () => {
    const { prisma } = makeWorld();
    const service = new PipelineService(prisma as never);
    const first = await service.createDeal(
      {
        contactId: 'contact-1',
        pipelineStageId: 'stage-0',
        title: 'Order kaos',
        value: 150000,
      },
      'agent-a',
    );
    const second = await service.createDeal(
      { contactId: 'contact-1', pipelineStageId: 'stage-0', title: 'Order topi' },
      'agent-a',
    );
    expect(first.position).toBe(0);
    expect(second.position).toBe(1);
    expect(first.history).toHaveLength(1);
    expect(first.history[0].fromStageName).toBeNull();
    expect(first.history[0].toStageName).toBe('Lead');
    expect(first.value).toBe(150000);
  });

  it('pindah kartu tercatat riwayat nama tahap asal dan tujuan', async () => {
    const { prisma } = makeWorld();
    const service = new PipelineService(prisma as never);
    const deal = await service.createDeal(
      { contactId: 'contact-1', pipelineStageId: 'stage-0', title: 'Order' },
      'agent-a',
    );
    const moved = await service.moveDeal(
      deal.id,
      { toPipelineStageId: 'stage-2' },
      'agent-a',
    );
    expect(moved.stageName).toBe('Lunas');
    expect(moved.history).toHaveLength(2);
    const latest = moved.history[moved.history.length - 1];
    expect(latest.fromStageName).toBe('Lead');
    expect(latest.toStageName).toBe('Lunas');
  });

  it('hapus tahap berisi kartu ditolak 409, tahap kosong boleh', async () => {
    const { prisma } = makeWorld();
    const service = new PipelineService(prisma as never);
    await service.createDeal(
      { contactId: 'contact-1', pipelineStageId: 'stage-0', title: 'Order' },
      'agent-a',
    );
    await expect(service.deleteStage('stage-0')).rejects.toMatchObject({
      status: 409,
    });
    await expect(service.deleteStage('stage-3')).resolves.toBeUndefined();
  });

  it('reorder harus berisi tepat semua tahap', async () => {
    const { prisma } = makeWorld();
    const service = new PipelineService(prisma as never);
    await expect(
      service.reorderStages(['stage-0', 'stage-1']),
    ).rejects.toMatchObject({ status: 400 });
    const board = await service.reorderStages([
      'stage-3',
      'stage-2',
      'stage-1',
      'stage-0',
    ]);
    expect(board.columns.map((c) => c.stage.name)).toEqual([
      'Terkirim',
      'Lunas',
      'Order',
      'Lead',
    ]);
  });

  it('tahap baru tanpa sortOrder ditaruh paling akhir', async () => {
    const { prisma } = makeWorld();
    const service = new PipelineService(prisma as never);
    const stage = await service.createStage({ name: 'Retur' });
    expect(stage.sortOrder).toBe(4);
  });
});
