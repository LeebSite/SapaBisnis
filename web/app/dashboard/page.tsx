"use client";

import { useCallback, useEffect, useState } from "react";

// Dashboard ringkasan Tahap 7: angka hari ini dalam batas hari WIB +
// 5 percakapan dan 5 order terbaru. Diperbarui otomatis tiap 15 detik;
// client SignalR realtime menyusul.
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type PercakapanTerbaru = {
  conversationId: string;
  contactName: string;
  contactPhone: string;
  status: string;
  lastMessage: string | null;
  lastMessageAt: string | null;
};

type OrderTerbaru = {
  orderId: string;
  contactName: string;
  total: number;
  status: string;
  createdAt: string;
};

type Ringkasan = {
  messagesToday: number;
  openConversations: number;
  ordersToday: number;
  revenueToday: number;
  bookingsToday: number;
  recentConversations: PercakapanTerbaru[];
  recentOrders: OrderTerbaru[];
};

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

function rupiah(nilai: number) {
  return new Intl.NumberFormat("id-ID", {
    style: "currency",
    currency: "IDR",
    maximumFractionDigits: 0,
  }).format(nilai);
}

function waktu(tanggal: string | null) {
  if (!tanggal) return "—";
  return new Date(tanggal).toLocaleString("id-ID", {
    day: "2-digit",
    month: "short",
    hour: "2-digit",
    minute: "2-digit",
  });
}

export default function HalamanDashboard() {
  const [masuk, setMasuk] = useState(false);
  const [ringkasan, setRingkasan] = useState<Ringkasan | null>(null);
  const [pesan, setPesan] = useState("");

  async function panggil(path: string, init?: RequestInit) {
    const res = await fetch(`${API_URL}${path}`, {
      ...init,
      headers: { Authorization: `Bearer ${token()}`, "Content-Type": "application/json", ...(init?.headers ?? {}) },
    });
    if (res.status === 401) {
      localStorage.removeItem("sapabisnis_token");
      window.location.href = "/";
      throw new Error("Sesi habis, silakan masuk lagi.");
    }
    return res;
  }

  const muatRingkasan = useCallback(async () => {
    try {
      const res = await panggil("/api/dashboard/summary");
      const data = await res.json().catch(() => null);
      if (res.ok) {
        setRingkasan(data);
        setPesan("");
      } else {
        setPesan(data?.message ?? "Gagal memuat ringkasan.");
      }
    } catch {
      setPesan("Gagal memuat ringkasan. Coba muat ulang.");
    }
  }, []);

  useEffect(() => {
    if (!token()) {
      window.location.href = "/";
      return;
    }
    setMasuk(true);
  }, []);

  useEffect(() => {
    if (!masuk) return;
    void muatRingkasan();
    const timer = setInterval(() => void muatRingkasan(), 15000);
    return () => clearInterval(timer);
  }, [masuk, muatRingkasan]);

  if (!masuk) return null;

  const kartu: { label: string; nilai: string }[] = ringkasan
    ? [
        { label: "Pesan hari ini", nilai: String(ringkasan.messagesToday) },
        { label: "Percakapan terbuka", nilai: String(ringkasan.openConversations) },
        { label: "Order hari ini", nilai: String(ringkasan.ordersToday) },
        { label: "Pemasukan hari ini", nilai: rupiah(ringkasan.revenueToday) },
        { label: "Booking hari ini", nilai: String(ringkasan.bookingsToday) },
      ]
    : [];

  return (
    <main className="inbox">
      <header className="inbox-header">
        <h1>Dashboard — SapaBisnis</h1>
        <span>
          <a href="/inbox">Inbox</a> • <a href="/pipeline">Pipeline</a> • <a href="/contacts">Kontak</a> •{" "}
          <a href="/catalog">Katalog</a> • <a href="/orders">Order &amp; Booking</a> •{" "}
          <a href="/templates">Template</a> • <a href="/broadcasts">Broadcast</a> •{" "}
          <button
            type="button"
            onClick={() => {
              localStorage.removeItem("sapabisnis_token");
              window.location.href = "/";
            }}
          >
            Keluar
          </button>
        </span>
      </header>

      {pesan && <p role="alert">{pesan}</p>}

      <section className="dashboard-kartu">
        {kartu.map((k) => (
          <article key={k.label} className="dashboard-stat">
            <p>{k.label}</p>
            <strong>{k.nilai}</strong>
          </article>
        ))}
      </section>

      <section>
        <h2>Percakapan terbaru</h2>
        {ringkasan && ringkasan.recentConversations.length === 0 && <p>Belum ada percakapan.</p>}
        <ul>
          {(ringkasan?.recentConversations ?? []).map((c) => (
            <li key={c.conversationId}>
              <a href="/inbox">
                <strong>{c.contactName}</strong> ({c.contactPhone}) — {c.status}
              </a>
              <p>{c.lastMessage ?? "Belum ada pesan."}</p>
              <small>{waktu(c.lastMessageAt)}</small>
            </li>
          ))}
        </ul>
      </section>

      <section>
        <h2>Order terbaru</h2>
        {ringkasan && ringkasan.recentOrders.length === 0 && <p>Belum ada order.</p>}
        <ul>
          {(ringkasan?.recentOrders ?? []).map((o) => (
            <li key={o.orderId}>
              <a href="/orders">
                <strong>{o.contactName}</strong> — {rupiah(o.total)} ({o.status})
              </a>
              <small>{waktu(o.createdAt)}</small>
            </li>
          ))}
        </ul>
      </section>
    </main>
  );
}
