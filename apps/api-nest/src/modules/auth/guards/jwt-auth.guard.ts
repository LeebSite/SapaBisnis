import { Injectable } from '@nestjs/common';
import { AuthGuard } from '@nestjs/passport';

// Wajib JWT access token yang valid (Authorization: Bearer <token>).
@Injectable()
export class JwtAuthGuard extends AuthGuard('jwt') {}
