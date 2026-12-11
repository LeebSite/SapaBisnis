// Konfigurasi aplikasi dari environment. Nilai rahasia (JWT_SECRET,
// DATABASE_URL) wajib diisi lewat .env / Docker — tidak ada default
// rahasia di kode.
export default () => ({
  port: parseInt(process.env.PORT ?? '5001', 10),
  databaseUrl: process.env.DATABASE_URL,
  redisUrl: process.env.REDIS_URL ?? 'redis://localhost:6379',
  jwt: {
    secret: process.env.JWT_SECRET,
    issuer: process.env.JWT_ISSUER ?? 'SapaBisnis',
    audience: process.env.JWT_AUDIENCE ?? 'SapaBisnis',
    accessExpiresIn: process.env.JWT_ACCESS_EXPIRES_IN ?? '15m',
    refreshExpiresDays: parseInt(
      process.env.JWT_REFRESH_EXPIRES_DAYS ?? '7',
      10,
    ),
  },
});
