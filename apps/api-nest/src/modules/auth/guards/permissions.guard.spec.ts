import { ForbiddenException } from '@nestjs/common';
import { describe, expect, it, vi } from 'vitest';
import { PermissionsGuard } from './permissions.guard';

function makeContext(permissions: string[]) {
  return {
    getHandler: () => ({}),
    getClass: () => ({}),
    switchToHttp: () => ({
      getRequest: () => ({ user: { permissions } }),
    }),
  } as never;
}

describe('PermissionsGuard', () => {
  it('melewatkan endpoint tanpa tanda permission', () => {
    const guard = new PermissionsGuard({
      getAllAndOverride: vi.fn(() => undefined),
    } as never);
    expect(guard.canActivate(makeContext([]))).toBe(true);
  });

  it('melewatkan pengguna yang memiliki permission wajib', () => {
    const guard = new PermissionsGuard({
      getAllAndOverride: vi.fn(() => ['inbox.reply']),
    } as never);
    expect(guard.canActivate(makeContext(['inbox.read', 'inbox.reply']))).toBe(
      true,
    );
  });

  it('menolak pengguna tanpa permission wajib', () => {
    const guard = new PermissionsGuard({
      getAllAndOverride: vi.fn(() => ['broadcasts.manage']),
    } as never);
    expect(() => guard.canActivate(makeContext(['inbox.read']))).toThrow(
      ForbiddenException,
    );
  });
});
