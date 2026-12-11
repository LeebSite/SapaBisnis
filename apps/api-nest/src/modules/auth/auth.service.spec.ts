import { UnauthorizedException } from '@nestjs/common';
import * as bcrypt from 'bcryptjs';
import { createHash } from 'node:crypto';
import { describe, expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';

const userRow = (passwordHash: string) => ({
  id: 'user-1',
  email: 'admin@demo.id',
  passwordHash,
  fullName: 'Admin Demo',
  isActive: true,
  roles: [
    {
      role: {
        name: 'Admin',
        permissions: [
          { permission: { key: 'inbox.read' } },
          { permission: { key: 'dashboard.read' } },
        ],
      },
    },
  ],
});

function makeService(prisma: Record<string, unknown>) {
  const jwt = { signAsync: vi.fn(async () => 'access-token') };
  const config = { get: vi.fn(() => 7) };
  return new AuthService(prisma as never, jwt as never, config as never);
}

describe('AuthService', () => {
  it('login benar menerbitkan token dan menyimpan hash refresh token', async () => {
    const passwordHash = await bcrypt.hash('rahasia-kuat', 4);
    const create = vi.fn(async () => ({}));
    const service = makeService({
      user: { findUnique: vi.fn(async () => userRow(passwordHash)) },
      refreshToken: { create },
    });

    const result = await service.login({
      email: 'Admin@Demo.id',
      password: 'rahasia-kuat',
    });

    expect(result.accessToken).toBe('access-token');
    expect(result.tokenType).toBe('Bearer');
    expect(result.user.roles).toEqual(['Admin']);
    expect(result.user.permissions).toEqual(['dashboard.read', 'inbox.read']);
    const storedHash = create.mock.calls[0][0].data.tokenHash;
    expect(storedHash).toBe(
      createHash('sha256').update(result.refreshToken).digest('hex'),
    );
    expect(storedHash).not.toBe(result.refreshToken);
  });

  it('login password salah ditolak', async () => {
    const passwordHash = await bcrypt.hash('rahasia-kuat', 4);
    const service = makeService({
      user: { findUnique: vi.fn(async () => userRow(passwordHash)) },
      refreshToken: { create: vi.fn() },
    });
    await expect(
      service.login({ email: 'admin@demo.id', password: 'salah' }),
    ).rejects.toBeInstanceOf(UnauthorizedException);
  });

  it('refresh merotasi token: lama dicabut, pasangan baru diterbitkan', async () => {
    const passwordHash = await bcrypt.hash('rahasia-kuat', 4);
    const update = vi.fn(async () => ({}));
    const create = vi.fn(async () => ({}));
    const service = makeService({
      refreshToken: {
        findUnique: vi.fn(async () => ({
          id: 'rt-1',
          revokedAt: null,
          expiresAt: new Date(Date.now() + 60_000),
          user: userRow(passwordHash),
        })),
        update,
        create,
      },
    });

    const result = await service.refresh({ refreshToken: 'token-lama' });
    expect(update).toHaveBeenCalledWith({
      where: { id: 'rt-1' },
      data: { revokedAt: expect.any(Date) },
    });
    expect(create).toHaveBeenCalledOnce();
    expect(result.refreshToken).not.toBe('token-lama');
  });

  it('refresh token kedaluwarsa ditolak', async () => {
    const passwordHash = await bcrypt.hash('rahasia-kuat', 4);
    const service = makeService({
      refreshToken: {
        findUnique: vi.fn(async () => ({
          id: 'rt-1',
          revokedAt: null,
          expiresAt: new Date(Date.now() - 1000),
          user: userRow(passwordHash),
        })),
        update: vi.fn(),
        create: vi.fn(),
      },
    });
    await expect(
      service.refresh({ refreshToken: 'token-lama' }),
    ).rejects.toBeInstanceOf(UnauthorizedException);
  });
});
