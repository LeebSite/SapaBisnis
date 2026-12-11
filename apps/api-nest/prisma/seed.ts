import { PrismaClient } from '@prisma/client';
import * as bcrypt from 'bcryptjs';
import {
  PERMISSION_KEYS,
  USER_ROLE_PERMISSION_KEYS,
} from '../src/common/permissions';

// Seed awal v2: permission, role Admin/User, tahap pipeline default,
// dan akun admin. Idempotent — aman dijalankan berulang (upsert).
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

  // Tahap pipeline default toko online (Tahap 3): Lead - Order - Lunas -
  // Terkirim, hanya bila belum ada tahap sama sekali. Label tahap bisa
  // diganti per usaha lewat API (mis. futsal: Lead - Booking - DP - Lunas),
  // jadi seed tidak pernah menimpa tahap yang sudah diubah pemilik usaha.
  const stageCount = await prisma.pipelineStage.count();
  if (stageCount === 0) {
    await prisma.pipelineStage.createMany({
      data: ['Lead', 'Order', 'Lunas', 'Terkirim'].map((name, sortOrder) => ({
        name,
        sortOrder,
      })),
    });
    console.log('Tahap pipeline default dibuat: Lead, Order, Lunas, Terkirim');
  }

  // FAQ contoh (Tahap 6): jawaban AI pertama kali jalan, meniru seed v1.
  // Isinya CONTOH umum, pemilik usaha WAJIB mengganti jam buka, cara
  // order, dan pengiriman dengan info usahanya sendiri lewat API/FAQ
  // sebelum AI dipakai melayani pelanggan. Hanya diisi bila belum ada
  // FAQ sama sekali, supaya FAQ yang sudah diubah tidak tertimpa.
  const faqCount = await prisma.faqDocument.count();
  if (faqCount === 0) {
    await prisma.faqDocument.createMany({
      data: [
        {
          question: 'Jam berapa toko buka?',
          answer:
            'Halo! Kami buka setiap hari pukul 09.00-21.00 WIB. Silakan mampir atau pesan lewat chat ini.',
          keywords: 'jam buka, operasional, buka jam berapa',
        },
        {
          question: 'Bagaimana cara memesan?',
          answer:
            'Untuk memesan, balas chat ini dengan nama produk dan jumlahnya. Admin kami akan buatkan order dan kirimkan kode QRIS untuk pembayaran.',
          keywords: 'cara order, cara pesan, pesan, order',
        },
        {
          question: 'Apakah bisa kirim ke luar kota?',
          answer:
            'Bisa! Kami melayani pengiriman ke seluruh Indonesia. Ongkos kirim dihitung setelah alamat lengkap kami terima.',
          keywords: 'kirim, pengiriman, luar kota, ongkir',
        },
      ],
    });
    console.log(
      'FAQ contoh dibuat (WAJIB diganti pemilik bisnis dengan info usahanya).',
    );
  }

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
