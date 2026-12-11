import { SetMetadata } from '@nestjs/common';
import type { PermissionKey } from '../../../common/permissions';

export const PERMISSIONS_KEY = 'permissions';

// Tandai endpoint dengan permission yang wajib dimiliki pengguna,
// mis. @Permissions('inbox.reply'). Dicek oleh PermissionsGuard.
export const Permissions = (...permissions: PermissionKey[]) =>
  SetMetadata(PERMISSIONS_KEY, permissions);
