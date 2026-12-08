import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "SapaBisnis — Masuk",
  description: "Self-hosted WhatsApp CRM untuk UMKM Indonesia.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="id">
      <body>{children}</body>
    </html>
  );
}
