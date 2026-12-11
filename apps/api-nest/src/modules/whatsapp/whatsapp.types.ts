// Tipe bersama modul WhatsApp Tahap 1 v2, meniru kontrak v1.

export type WhatsAppProviderName = 'cloud' | 'evolution';

// Satu pesan WhatsApp masuk dari provider mana pun, hasil parsing webhook.
// Job antrean whatsapp-inbound membawa bentuk ini.
export interface IncomingWhatsAppMessage {
  provider: WhatsAppProviderName;
  externalMessageId: string | null;
  fromPhoneNumber: string;
  senderName: string | null;
  body: string;
  messageType: string;
  // ISO string waktu pesan menurut provider.
  sentAt: string;
}

// Hasil simpan pesan masuk, disiarkan ke inbox lewat event MessageReceived.
// Bentuknya sama dengan IncomingMessageDto v1.
export interface IncomingMessageDto {
  conversationId: string;
  messageId: string;
  phoneNumber: string;
  contactName: string | null;
  body: string;
  messageType: string;
  sentAt: string;
  aiEnabled: boolean;
  // False bila pesan ini duplikat webhook yang sudah tersimpan.
  isNew: boolean;
}
