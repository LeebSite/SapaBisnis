"use client";

import { useCallback, useEffect, useState } from "react";

// Katalog minimal Tahap 4: daftar item + buat/ubah status tersedia-habis/
// hapus. Daftar diperbarui otomatis tiap 15 detik; siaran SignalR
// realtime menyusul (API sudah menyiarkan CatalogItemChanged lewat
// hub /hubs/inbox).
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type Item = {
  id: string;
  name: string;
  description: string | null;
  category: string | null;
  price: number;
  isAvailable: boolean;
};

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

export default function HalamanKatalog() {
  const [masuk, setMasuk] = useState(false);
  const [daftar, setDaftar] = useState<Item[]>([]);
  const [cari, setCari] = useState("");
  const [hanyaTersedia, setHanyaTersedia] = useState(false);
  const [nama, setNama] = useState("");
  const [harga, setHarga] = useState("");
  const [deskripsi, setDeskripsi] = useState("");
  const [pesan, setPesan] = useState("");
  const [sibuk, setSibuk] = useState(false);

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

  const muatDaftar = useCallback(async () => {
    try {
      const query = new URLSearchParams({ pageSize: "50" });
      if (cari.trim()) query.set("search", cari.trim());
      if (hanyaTersedia) query.set("availableOnly", "true");
      const res = await panggil(`/api/catalog?${query}`);
      const data = await res.json().catch(() => null);
      if (res.ok) setDaftar(data?.items ?? []);
    } catch {
      // Biarkan daftar lama tampil; tombol Muat ulang bisa dicoba lagi.
    }
  }, [cari, hanyaTersedia]);

  useEffect(() => {
    if (!token()) {
      window.location.href = "/";
      return;
    }
    setMasuk(true);
  }, []);

  useEffect(() => {
    if (!masuk) return;
    void muatDaftar();
    const timer = setInterval(muatDaftar, 15000);
    return () => clearInterval(timer);
  }, [masuk, muatDaftar]);

  async function ubahStatus(item: Item) {
    setPesan("");
    try {
      const res = await panggil(`/api/catalog/${item.id}`, {
        method: "PUT",
        body: JSON.stringify({
          name: item.name,
          description: item.description,
          category: item.category,
          price: item.price,
          isAvailable: !item.isAvailable,
        }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) setPesan(data?.message ?? `Ubah status gagal (${res.status}).`);
      await muatDaftar();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    }
  }

  async function hapus(item: Item) {
    setPesan("");
    const res = await panggil(`/api/catalog/${item.id}`, { method: "DELETE" });
    if (!res.ok) setPesan("Hapus item gagal.");
    await muatDaftar();
  }

  async function buatItem(e: React.FormEvent) {
    e.preventDefault();
    if (!nama.trim()) return;
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil("/api/catalog", {
        method: "POST",
        body: JSON.stringify({
          name: nama,
          description: deskripsi || null,
          category: null,
          price: Number(harga) || 0,
          isAvailable: true,
        }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Buat item gagal (${res.status}).`);
        return;
      }
      setNama("");
      setHarga("");
      setDeskripsi("");
      await muatDaftar();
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
        <h1>Katalog — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/inbox">Inbox</a> • <a href="/pipeline">Pipeline</a> • <a href="/orders">Order & Booking</a> •{" "}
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
        <input value={cari} onChange={(e) => setCari(e.target.value)} placeholder="Cari item" />
        <label>
          <input type="checkbox" checked={hanyaTersedia} onChange={(e) => setHanyaTersedia(e.target.checked)} /> Hanya tersedia
        </label>
        <button type="button" onClick={() => void muatDaftar()}>
          Muat ulang
        </button>
      </div>

      <div className="inbox-badan">
        <aside className="inbox-daftar">
          {daftar.length === 0 && <p className="inbox-kosong">Belum ada item katalog.</p>}
          {daftar.map((item) => (
            <div key={item.id} className="inbox-item">
              <strong>
                {item.name} {!item.isAvailable && "(habis)"}
              </strong>
              <span>Rp{item.price.toLocaleString("id-ID")}</span>
              <small>{item.description ?? "—"}</small>
              <div className="inbox-aksi">
                <button type="button" onClick={() => void ubahStatus(item)}>
                  {item.isAvailable ? "Tandai habis" : "Tandai tersedia"}
                </button>
                <button type="button" onClick={() => void hapus(item)}>
                  Hapus
                </button>
              </div>
            </div>
          ))}
        </aside>

        <section className="inbox-detail">
          <h2>Tambah item katalog</h2>
          <form onSubmit={buatItem} className="inbox-bawah">
            <input value={nama} onChange={(e) => setNama(e.target.value)} placeholder="Nama item, mis. Kaos polos" maxLength={200} />
            <input value={harga} onChange={(e) => setHarga(e.target.value)} placeholder="Harga (Rp)" inputMode="numeric" />
            <input value={deskripsi} onChange={(e) => setDeskripsi(e.target.value)} placeholder="Deskripsi (opsional)" maxLength={2000} />
            <button type="submit" disabled={sibuk || !nama.trim()}>
              {sibuk ? "Menyimpan..." : "Tambah item"}
            </button>
          </form>
          {pesan && <p className="pesan">{pesan}</p>}
          <p>
            Item habis tidak bisa dimasukkan ke order — tandai habis di sini,
            lalu coba buat order berisi item itu di halaman Order &amp; Booking.
          </p>
        </section>
      </div>
    </main>
  );
}
