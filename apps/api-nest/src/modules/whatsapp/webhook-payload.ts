import { createHmac, timingSafeEqual } from 'node:crypto';
import type { IncomingWhatsAppMessage } from './whatsapp.types';

// Parsing payload webhook + verifikasi signature, dipisah dari controller
// supaya mudah diuji. Bentuk payload mengikuti Meta Cloud API dan
// Evolution API, sama seperti yang dibaca WhatsAppWebhookController v1.

type JsonObject = Record<string, unknown>;

function asObject(value: unknown): JsonObject {
  return typeof value === 'object' && value !== null
    ? (value as JsonObject)
    : {};
}

function asArray(value: unknown): unknown[] {
  return Array.isArray(value) ? value : [];
}

function asString(value: unknown): string | null {
  if (typeof value === 'string') return value;
  if (typeof value === 'number') return String(value);
  return null;
}

function parseUnixSeconds(value: string | null): string {
  const seconds = value ? Number.parseInt(value, 10) : NaN;
  if (Number.isFinite(seconds) && seconds > 0) {
    return new Date(seconds * 1000).toISOString();
  }
  return new Date().toISOString();
}

// Payload Meta: entry[].changes[].value.{contacts,messages}.
// Pesan non-teks disimpan sebagai placeholder "[Pesan image]" dan
// sejenisnya, isi medianya belum diunduh (sama seperti v1).
export function parseCloudWebhook(
  payload: unknown,
): IncomingWhatsAppMessage[] {
  const messages: IncomingWhatsAppMessage[] = [];
  for (const entry of asArray(asObject(payload).entry)) {
    for (const change of asArray(asObject(entry).changes)) {
      const value = asObject(asObject(change).value);
      const senderName = asString(
        asObject(asObject(asArray(value.contacts)[0]).profile).name,
      );
      for (const raw of asArray(value.messages)) {
        const message = asObject(raw);
        const type = asString(message.type) ?? 'text';
        const body =
          type === 'text'
            ? asString(asObject(message.text).body)
            : `[Pesan ${type}]`;
        const from = asString(message.from);
        if (!from?.trim() || !body?.trim()) {
          continue;
        }
        messages.push({
          provider: 'cloud',
          externalMessageId: asString(message.id),
          fromPhoneNumber: from,
          senderName,
          body,
          messageType: type,
          sentAt: parseUnixSeconds(asString(message.timestamp)),
        });
      }
    }
  }
  return messages;
}

// Payload Evolution: event "messages.upsert", data.key.{remoteJid,id,fromMe},
// data.message.{conversation,extendedTextMessage.text,imageMessage.caption,
// videoMessage.caption}, data.pushName, data.messageTimestamp.
// Mengembalikan null bila event harus diabaikan (bukan messages.upsert,
// pesan dari nomor sendiri, atau isi kosong) — sama seperti v1.
export function parseEvolutionWebhook(
  payload: unknown,
): IncomingWhatsAppMessage | null {
  const root = asObject(payload);
  if (asString(root.event) !== 'messages.upsert') {
    return null;
  }
  const data = asObject(root.data);
  const key = asObject(data.key);
  if (key.fromMe === true) {
    return null;
  }
  const from = asString(key.remoteJid);
  const messageNode = asObject(data.message);
  const body =
    asString(messageNode.conversation) ??
    asString(asObject(messageNode.extendedTextMessage).text) ??
    asString(asObject(messageNode.imageMessage).caption) ??
    asString(asObject(messageNode.videoMessage).caption);
  if (!from?.trim() || !body?.trim()) {
    return null;
  }
  return {
    provider: 'evolution',
    externalMessageId: asString(key.id),
    fromPhoneNumber: from,
    senderName: asString(data.pushName),
    body,
    messageType: 'text',
    sentAt: parseUnixSeconds(asString(data.messageTimestamp)),
  };
}

// Verifikasi X-Hub-Signature-256: "sha256=" + hex HMAC-SHA256
// (App Secret, body mentah). Perbandingan constant-time.
export function verifyCloudSignature(
  rawBody: Buffer,
  header: string | undefined,
  appSecret: string,
): boolean {
  if (!header || !header.startsWith('sha256=')) {
    return false;
  }
  const expected =
    'sha256=' +
    createHmac('sha256', appSecret).update(rawBody).digest('hex');
  const expectedBuffer = Buffer.from(expected, 'utf8');
  const headerBuffer = Buffer.from(header, 'utf8');
  return (
    expectedBuffer.length === headerBuffer.length &&
    timingSafeEqual(expectedBuffer, headerBuffer)
  );
}
