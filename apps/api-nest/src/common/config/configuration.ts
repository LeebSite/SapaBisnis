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
  // WhatsApp (Tahap 1 v2) — nama env sama dengan v1 agar .env yang sama
  // bisa dipakai kedua edisi. Token/secret tidak punya default di kode.
  whatsapp: {
    // Provider aktif: "cloud" (Meta Cloud API, default) atau "evolution".
    provider: process.env.WHATSAPP_PROVIDER ?? 'cloud',
    cloudToken: process.env.WHATSAPP_CLOUD_TOKEN ?? '',
    cloudPhoneNumberId: process.env.WHATSAPP_CLOUD_PHONE_NUMBER_ID ?? '',
    // Token verifikasi webhook Meta (hub.verify_token).
    verifyToken: process.env.WHATSAPP_CLOUD_VERIFY_TOKEN ?? '',
    // App Secret Meta untuk verifikasi signature X-Hub-Signature-256.
    // Kosong = verifikasi dimatikan + warning (development saja).
    cloudAppSecret: process.env.WHATSAPP_CLOUD_APP_SECRET ?? '',
    evolutionUrl: process.env.EVOLUTION_URL ?? 'http://localhost:8082',
    evolutionApiKey: process.env.EVOLUTION_API_KEY ?? '',
    evolutionInstance: process.env.EVOLUTION_INSTANCE ?? 'default',
  },
  // Midtrans QRIS (Tahap 5 v2) — nama env sama dengan v1. Server Key
  // tidak punya default di kode; kosong/CHANGE_ME = charge ditolak.
  // Broadcast (Tahap 6 v2) — laju kirim dibatasi anti-spam seperti v1.
  broadcast: {
    messagesPerMinute: parseInt(
      process.env.BROADCAST_MESSAGES_PER_MINUTE ?? '20',
      10,
    ),
    maxRecipients: parseInt(
      process.env.BROADCAST_MAX_RECIPIENTS ?? '500',
      10,
    ),
  },
  // AI agent (Tahap 6 v2). Provider "rule" bawaan tanpa kunci;
  // "openai" butuh AI_API_KEY (fail fast saat startup bila kosong).
  // AI_ENABLED=false adalah saklar darurat semua percakapan.
  ai: {
    enabled: process.env.AI_ENABLED !== 'false',
    provider: process.env.AI_PROVIDER ?? 'rule',
    apiKey: process.env.AI_API_KEY ?? '',
    model: process.env.AI_MODEL ?? 'gpt-4o-mini',
    baseUrl: process.env.AI_BASE_URL ?? 'https://api.openai.com/v1',
  },
  midtrans: {
    serverKey: process.env.MIDTRANS_SERVER_KEY ?? '',
    clientKey: process.env.MIDTRANS_CLIENT_KEY ?? '',
    isProduction: process.env.MIDTRANS_IS_PRODUCTION === 'true',
  },
});
