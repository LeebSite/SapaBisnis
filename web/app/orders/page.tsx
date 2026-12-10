"use client";

import { useCallback, useEffect, useState } from "react";

// Order & Booking minimal Tahap 4: daftar order + buat order dari
// kontak dan item katalog, daftar booking + buat slot booking.
// Total order dihitung server dari harga katalog. Daftar diperbarui
// otomatis tiap 15 detik; siaran SignalR realtime menyusul (API sudah
// menyiarkan OrderCreated / BookingCreated lewat hub /hubs/inbox).
// Tahap 5: tombol "Bayar QRIS" membuat charge Midtrans dan menampilkan
// gambar QR supaya pelanggan bisa scan dan bayar; status order berubah
// jadi Paid otomatis setelah webhook Midtrans.
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type ItemKatalog = { id: string; name: string; price: number; isAvailable: boolean };
type Kontak = { id: string; phoneNumber: string; name: string | null };
type BarisOrder = { catalogItemId: string; name: string; price: number; quantity: number; subtotal: number };
type Order = {
  id: string;
  contactName: string | null;
  contactPhone: string;
  status: string;
  total: number;
  items: BarisOrder[];
  createdAt: string;
};
type Booking = {
  id: string;
  contactName: string | null;
  contactPhone: string;
  resource: string;
  startAt: string;
  endAt: string;
  status: string;
};
type Pembayaran = { id: string; orderId: string; status: string; grossAmount: number; qrCodeUrl: string | null };

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

function rupiah(nilai: number) {
  return `Rp${nilai.toLocaleString("id-ID")}`;
}

export default function HalamanOrderBooking() {
  const [masuk, setMasuk] = useState(false);
  const [orders, setOrders] = useState<Order[]>([]);
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [katalog, setKatalog] = useState<ItemKatalog[]>([]);
  const [kontak, setKontak] = useState<Kontak[]>([]);
  const [kontakId, setKontakId] = useState("");
  const [itemId, setItemId] = useState("");
  const [jumlah, setJumlah] = useState("1");
  const [keranjang, setKeranjang] = useState<BarisOrder[]>([]);
  const [resource, setResource] = useState("");
  const [mulai, setMulai] = useState("");
  const [selesai, setSelesai] = useState("");
  const [pesan, setPesan] = useState("");
  const [sibuk, setSibuk] = useState(false);
  const [pembayaran, setPembayaran] = useState<Record<string, Pembayaran>>({});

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

  const muatSemua = useCallback(async () => {
    try {
      const [rOrders, rBookings, rKatalog, rKontak] = await Promise.all([
        panggil("/api/orders?pageSize=20"),
        panggil("/api/bookings?pageSize=20"),
        panggil("/api/catalog?availableOnly=true&pageSize=100"),
        panggil("/api/contacts?pageSize=100"),
      ]);
      if (rOrders.ok) setOrders((await rOrders.json().catch(() => null))?.items ?? []);
      if (rBookings.ok) setBookings((await rBookings.json().catch(() => null))?.items ?? []);
      if (rKatalog.ok) setKatalog((await rKatalog.json().catch(() => null))?.items ?? []);
      if (rKontak.ok) setKontak((await rKontak.json().catch(() => null))?.items ?? []);
    } catch {
      // Biarkan daftar lama tampil; tombol Muat ulang bisa dicoba lagi.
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
    void muatSemua();
    const timer = setInterval(muatSemua, 15000);
    return () => clearInterval(timer);
  }, [masuk, muatSemua]);

  function tambahKeKeranjang() {
    const item = katalog.find((k) => k.id === itemId);
    if (!item) return;
    const qty = Math.max(1, Number(jumlah) || 1);
    setKeranjang((lama) => {
      const ada = lama.find((b) => b.catalogItemId === item.id);
      if (ada) {
        return lama.map((b) =>
          b.catalogItemId === item.id
            ? { ...b, quantity: b.quantity + qty, subtotal: b.price * (b.quantity + qty) }
            : b,
        );
      }
      return [...lama, { catalogItemId: item.id, name: item.name, price: item.price, quantity: qty, subtotal: item.price * qty }];
    });
  }

  async function buatOrder(e: React.FormEvent) {
    e.preventDefault();
    if (!kontakId || keranjang.length === 0) return;
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil("/api/orders", {
        method: "POST",
        body: JSON.stringify({
          contactId: kontakId,
          conversationId: null,
          dealId: null,
          notes: null,
          items: keranjang.map((b) => ({ catalogItemId: b.catalogItemId, quantity: b.quantity })),
        }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Buat order gagal (${res.status}).`);
        return;
      }
      setKeranjang([]);
      await muatSemua();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    } finally {
      setSibuk(false);
    }
  }

  async function bayarQris(orderId: string) {
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil(`/api/payments/orders/${orderId}/qris`, { method: "POST" });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Buat pembayaran gagal (${res.status}).`);
        return;
      }
      setPembayaran((lama) => ({ ...lama, [orderId]: data }));
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    } finally {
      setSibuk(false);
    }
  }

  async function muatPembayaran(orderId: string) {
    try {
      const res = await panggil(`/api/payments/orders/${orderId}`);
      const data = await res.json().catch(() => null);
      if (!res.ok || !Array.isArray(data) || data.length === 0) {
        setPesan("Belum ada pembayaran untuk order ini.");
        return;
      }
      setPembayaran((lama) => ({ ...lama, [orderId]: data[0] }));
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    }
  }

  async function buatBooking(e: React.FormEvent) {
    e.preventDefault();
    if (!kontakId || !resource.trim() || !mulai || !selesai) return;
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil("/api/bookings", {
        method: "POST",
        body: JSON.stringify({
          contactId: kontakId,
          catalogItemId: null,
          resource: resource.trim(),
          startAt: new Date(mulai).toISOString(),
          endAt: new Date(selesai).toISOString(),
          notes: null,
          orderId: null,
        }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Buat booking gagal (${res.status}).`);
        return;
      }
      setResource("");
      setMulai("");
      setSelesai("");
      await muatSemua();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    } finally {
      setSibuk(false);
    }
  }

  if (!masuk) return null;

  return (
    <main className="inbox">
      <header className="inbox-header">
        <h1>Order &amp; Booking — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/inbox">Inbox</a> • <a href="/catalog">Katalog</a> • <a href="/pipeline">Pipeline</a> •{" "}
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

      <div className="inbox-filter">
        <button type="button" onClick={() => void muatSemua()}>
          Muat ulang
        </button>
        <select value={kontakId} onChange={(e) => setKontakId(e.target.value)}>
          <option value="">Pilih kontak (untuk order &amp; booking)</option>
          {kontak.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name ?? c.phoneNumber} ({c.phoneNumber})
            </option>
          ))}
        </select>
      </div>

      <section className="inbox-detail">
        <h2>Buat order</h2>
        <form onSubmit={buatOrder} className="inbox-bawah">
          <select value={itemId} onChange={(e) => setItemId(e.target.value)}>
            <option value="">Pilih item katalog (hanya yang tersedia)</option>
            {katalog.map((k) => (
              <option key={k.id} value={k.id}>
                {k.name} — {rupiah(k.price)}
              </option>
            ))}
          </select>
          <input value={jumlah} onChange={(e) => setJumlah(e.target.value)} placeholder="Jumlah" inputMode="numeric" />
          <button type="button" onClick={tambahKeKeranjang} disabled={!itemId}>
            Tambah ke order
          </button>
          <button type="submit" disabled={sibuk || !kontakId || keranjang.length === 0}>
            {sibuk ? "Menyimpan..." : `Buat order (${rupiah(keranjang.reduce((s, b) => s + b.subtotal, 0))})`}
          </button>
        </form>
        {keranjang.map((b) => (
          <p key={b.catalogItemId}>
            {b.name} × {b.quantity} — {rupiah(b.subtotal)}
          </p>
        ))}
        <h3>Daftar order</h3>
        {orders.length === 0 && <p>Belum ada order.</p>}
        {orders.map((o) => (
          <div key={o.id}>
            <p>
              <strong>{o.contactName ?? o.contactPhone}</strong> — {o.status} • {rupiah(o.total)} •{" "}
              {o.items.map((i) => `${i.name} ×${i.quantity}`).join(", ")}
            </p>
            {o.status === "Created" && (
              <button type="button" onClick={() => void bayarQris(o.id)} disabled={sibuk}>
                Bayar QRIS
              </button>
            )}
            <button type="button" onClick={() => void muatPembayaran(o.id)}>
              Cek pembayaran
            </button>
            {pembayaran[o.id] && (
              <p>
                Pembayaran: {pembayaran[o.id].status} • {rupiah(pembayaran[o.id].grossAmount)}
                {pembayaran[o.id].qrCodeUrl && pembayaran[o.id].status === "pending" && (
                  <>
                    <br />
                    {/* eslint-disable-next-line @next/next/no-img-element */}
                    <img src={pembayaran[o.id].qrCodeUrl!} alt="Kode QRIS untuk membayar order" width={200} height={200} />
                  </>
                )}
              </p>
            )}
          </div>
        ))}
      </section>

      <section className="inbox-detail">
        <h2>Buat booking</h2>
        <form onSubmit={buatBooking} className="inbox-bawah">
          <input value={resource} onChange={(e) => setResource(e.target.value)} placeholder="Resource, mis. Lapangan 1" maxLength={200} />
          <input type="datetime-local" value={mulai} onChange={(e) => setMulai(e.target.value)} />
          <input type="datetime-local" value={selesai} onChange={(e) => setSelesai(e.target.value)} />
          <button type="submit" disabled={sibuk || !kontakId || !resource.trim() || !mulai || !selesai}>
            {sibuk ? "Menyimpan..." : "Buat booking"}
          </button>
        </form>
        <h3>Daftar booking</h3>
        {bookings.length === 0 && <p>Belum ada booking.</p>}
        {bookings.map((b) => (
          <p key={b.id}>
            <strong>{b.resource}</strong> — {b.contactName ?? b.contactPhone} • {b.status} •{" "}
            {new Date(b.startAt).toLocaleString("id-ID")} s.d. {new Date(b.endAt).toLocaleString("id-ID")}
          </p>
        ))}
        {pesan && <p className="pesan">{pesan}</p>}
      </section>
    </main>
  );
}
