import { Injectable, UnauthorizedException } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { JwtService } from '@nestjs/jwt';
import * as bcrypt from 'bcryptjs';
import { createHash, randomBytes } from 'node:crypto';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { AuthenticatedUser, AuthTokens } from './auth.types';
import type { LoginDto } from './dto/login.dto';
import type { RefreshDto } from './dto/refresh.dto';

// Autentikasi meniru v1 (.NET): access token JWT berumur pendek +
// refresh token acak yang hanya disimpan sebagai hash SHA-256 dan
// dirotasi setiap kali dipakai.
@Injectable()
export class AuthService {
  constructor(
    private readonly prisma: PrismaService,
    private readonly jwt: JwtService,
    private readonly config: ConfigService,
  ) {}

  async login(dto: LoginDto): Promise<AuthTokens> {
    const user = await this.prisma.user.findUnique({
      where: { email: dto.email.trim().toLowerCase() },
      include: {
        roles: {
          include: {
            role: {
              include: { permissions: { include: { permission: true } } },
            },
          },
        },
      },
    });
    // Pesan sama untuk email tidak ada / password salah / akun nonaktif
    // agar tidak membocorkan email mana yang terdaftar.
    if (!user || !user.isActive) {
      throw new UnauthorizedException('Email atau password salah');
    }
    const passwordOk = await bcrypt.compare(dto.password, user.passwordHash);
    if (!passwordOk) {
      throw new UnauthorizedException('Email atau password salah');
    }
    return this.issueTokens(this.toAuthenticatedUser(user));
  }

  async refresh(dto: RefreshDto): Promise<AuthTokens> {
    const tokenHash = this.hashRefreshToken(dto.refreshToken);
    const stored = await this.prisma.refreshToken.findUnique({
      where: { tokenHash },
      include: {
        user: {
          include: {
            roles: {
              include: {
                role: {
                  include: { permissions: { include: { permission: true } } },
                },
              },
            },
          },
        },
      },
    });
    if (
      !stored ||
      stored.revokedAt ||
      stored.expiresAt.getTime() <= Date.now() ||
      !stored.user.isActive
    ) {
      throw new UnauthorizedException('Refresh token tidak valid');
    }
    // Rotasi: token lama dicabut, pasangan token baru diterbitkan.
    await this.prisma.refreshToken.update({
      where: { id: stored.id },
      data: { revokedAt: new Date() },
    });
    return this.issueTokens(this.toAuthenticatedUser(stored.user));
  }

  private async issueTokens(user: AuthenticatedUser): Promise<AuthTokens> {
    const accessToken = await this.jwt.signAsync({
      sub: user.id,
      email: user.email,
      fullName: user.fullName,
      roles: user.roles,
      permissions: user.permissions,
    });
    const refreshToken = randomBytes(48).toString('base64url');
    const refreshExpiresDays =
      this.config.get<number>('jwt.refreshExpiresDays') ?? 7;
    await this.prisma.refreshToken.create({
      data: {
        userId: user.id,
        tokenHash: this.hashRefreshToken(refreshToken),
        expiresAt: new Date(
          Date.now() + refreshExpiresDays * 24 * 60 * 60 * 1000,
        ),
      },
    });
    return { accessToken, refreshToken, tokenType: 'Bearer', user };
  }

  private hashRefreshToken(token: string): string {
    return createHash('sha256').update(token).digest('hex');
  }

  private toAuthenticatedUser(user: {
    id: string;
    email: string;
    fullName: string;
    roles: {
      role: {
        name: string;
        permissions: { permission: { key: string } }[];
      };
    }[];
  }): AuthenticatedUser {
    const roles = user.roles.map((entry) => entry.role.name);
    const permissions = [
      ...new Set(
        user.roles.flatMap((entry) =>
          entry.role.permissions.map((rp) => rp.permission.key),
        ),
      ),
    ].sort();
    return {
      id: user.id,
      email: user.email,
      fullName: user.fullName,
      roles,
      permissions,
    };
  }
}
