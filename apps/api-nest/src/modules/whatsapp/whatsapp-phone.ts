// Normalisasi nomor WhatsApp ke format digit saja, tanpa "+".
// Meta Cloud API dan Evolution API sama-sama memakai format ini.
// Meniru WhatsAppPhone.Normalize di v1 (.NET).
export function normalizeWhatsAppPhone(raw: string | null | undefined): string {
  if (!raw || raw.trim() === '') {
    return '';
  }

  // "6281234567890@s.whatsapp.net" (remoteJid Evolution) -> "6281234567890".
  const at = raw.indexOf('@');
  const number = at >= 0 ? raw.slice(0, at) : raw;
  let digits = number.replace(/\D/g, '');

  // Nomor lokal "0812..." diubah ke "62812..." (kode negara Indonesia).
  if (digits.startsWith('0')) {
    digits = '62' + digits.slice(1);
  }

  return digits;
}
