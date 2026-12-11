import { PrismaClient } from '@prisma/client';
import * as bcrypt from 'bcryptjs';
import {
  PERMISSION_KEYS,
  USER_ROLE_PERMISSION_KEYS,
} from '../src/common/permissions';

// Seed awal v2: permission, role Admin/User, dan akun admin.
// Idempotent — aman dijalankan berulang (upsert).
const prisma = new PrismaClient();

async function main(): Promise<void> {
  for (const key of PERMISSION_KEYS) {
    await prisma.permission.upsert({
      where: { key },
      update: {},
      create: { key, description: `Izin ${key}` },
    });
  }

  const adminRole = await prisma.role.upsert({
    where: { name: 'Admin' },
    update: {},
    create: { name: 'Admin', description: 'Administrator sistem' },
  });
  const userRole = await prisma.role.upsert({
    where: { name: 'User' },
    update: {},
    create: { name: 'User', description: 'Pengguna biasa (Agent)' },
  });

  const allPermissions = await prisma.permission.findMany();
  // Admin mendapat semua permission.
  await prisma.rolePermission.createMany({
    data: allPermissions.map((p) => ({
      roleId: adminRole.id,
      permissionId: p.id,
    })),
    skipDuplicates: true,
  });
  // User (Agent) mendapat subset meniru seed v1.
  const userPermissions = allPermissions.filter((p) =>
    (USER_ROLE_PERMISSION_KEYS as readonly string[]).includes(p.key),
  );
  await prisma.rolePermission.createMany({
    data: userPermissions.map((p) => ({
      roleId: userRole.id,
      permissionId: p.id,
    })),
    skipDuplicates: true,
  });

  const adminEmail = process.env.SEED_ADMIN_EMAIL ?? 'admin@demo.id';
  const adminPassword = process.env.SEED_ADMIN_PASSWORD;
  if (!adminPassword || adminPassword === 'CHANGE_ME') {
    console.warn(
      'SEED_ADMIN_PASSWORD belum diisi — akun admin tidak dibuat. ' +
        'Isi di .env lalu jalankan ulang: npm run prisma:seed',
    );
    return;
  }

  const existing = await prisma.user.findUnique({
    where: { email: adminEmail },
  });
  if (!existing) {
    const passwordHash = await bcrypt.hash(adminPassword, 12);
    const admin = await prisma.user.create({
      data: { email: adminEmail, passwordHash, fullName: 'Administrator' },
    });
    await prisma.userRole.create({
      data: { userId: admin.id, roleId: adminRole.id },
    });
    console.log(`Akun admin dibuat: ${adminEmail}`);
  } else {
    console.log(`Akun admin sudah ada: ${adminEmail}`);
  }
}

main()
  .catch((error) => {
    console.error(error);
    process.exit(1);
  })
  .finally(() => prisma.$disconnect());
