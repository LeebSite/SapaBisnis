// Renderer placeholder template pesan, meniru TemplateRenderer v1:
// {{nama}} diganti nama kontak (atau "Pelanggan" bila kosong) dan
// {{nomor}} diganti nomor WhatsApp kontak. Placeholder lain dibiarkan
// apa adanya supaya kesalahan ketik terlihat, bukan hilang diam-diam.
export function renderTemplate(
  body: string,
  contact: { name: string | null; phoneNumber: string },
): string {
  return body
    .replaceAll('{{nama}}', contact.name?.trim() || 'Pelanggan')
    .replaceAll('{{nomor}}', contact.phoneNumber);
}
