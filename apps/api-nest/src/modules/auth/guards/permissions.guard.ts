import {
  CanActivate,
  ExecutionContext,
  ForbiddenException,
  Injectable,
} from '@nestjs/common';
import { Reflector } from '@nestjs/core';
import type { AuthenticatedUser } from '../auth.types';
import { PERMISSIONS_KEY } from '../decorators/permissions.decorator';

// Menolak request bila pengguna tidak memiliki semua permission yang
// ditandai @Permissions(...) pada endpoint. Endpoint tanpa tanda
// dibiarkan lewat (cukup terautentikasi).
@Injectable()
export class PermissionsGuard implements CanActivate {
  constructor(private readonly reflector: Reflector) {}

  canActivate(context: ExecutionContext): boolean {
    const required = this.reflector.getAllAndOverride<string[]>(
      PERMISSIONS_KEY,
      [context.getHandler(), context.getClass()],
    );
    if (!required || required.length === 0) {
      return true;
    }
    const request = context.switchToHttp().getRequest();
    const user = request.user as AuthenticatedUser | undefined;
    const owned = new Set(user?.permissions ?? []);
    const missing = required.filter((key) => !owned.has(key));
    if (missing.length > 0) {
      throw new ForbiddenException(
        `Permission tidak cukup: ${missing.join(', ')}`,
      );
    }
    return true;
  }
}
