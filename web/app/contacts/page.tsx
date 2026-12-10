"use client";

import { useCallback, useEffect, useState } from "react";

// Daftar kontak minimal Tahap 3: cari nama/nomor, filter label & opt-in,
// detail + riwayat chat per kontak + kartu deal-nya, buat/ubah/hapus.
// Daftar diperbarui otomatis tiap 15 detik; siaran SignalR realtime
// menyusul (API sudah menyiarkan ContactChanged lewat hub /hubs/inbox).
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type Kontak = {
  id: string;
  phoneNumber: string;
  name: string | null;
  source: string;
  optInBroadcast: boolean;
  labels: string[];
  lastSeenAt: string | null;
  conversationCount: number;
  dealCount: number;
};

type Pesan = { id: string; direction: string; sender: string; body: string; sentAt: string };
type PercakapanKontak = { id: string; status: string; messages: Pesan[] };
type DealKontak = { id: string; title: string; stageName: string; value: number; position: number };
type DetailKontak = { contact: Kontak; conversations: PercakapanKontak[]; deals: DealKontak[] };

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

export default function HalamanKontak() {
  const [masuk, setMasuk] = useState(false);
  const [daftar, setDaftar] = useState<Kontak[]>([]);
  const [cari, setCari] = useState("");
  const [filterLabel, setFilterLabel] = useState("");
  const [terpilih, setTerpilih] = useState<DetailKontak | null>(null);
  const [nomor, setNomor] = useState("");
  const [nama, setNama] = useState("");
  const [labels, setLabels] = useState("");
  const [optIn, setOptIn] = useState(false);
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
      const query = new URLSearchParams({ pageSize: "20" });
      if (cari.trim()) query.set("search", cari.trim());
      if (filterLabel.trim()) query.set("label", filterLabel.trim());
      const res = await panggil(`/api/contacts?${query}`);
      const data = await res.json().catch(() => null);
      if (res.ok) setDaftar(data?.items ?? []);
    } catch {
      // Biarkan daftar lama tampil; tombol Muat ulang bisa dicoba lagi.
    }
  }, [cari, filterLabel]);

  const muatDetail = useCallback(async (id: string) => {
    const res = await panggil(`/api/contacts/${id}`);
    const data = await res.json().catch(() => null);
    if (res.ok) setTerpilih(data);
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
    void muatDaftar();
    const timer = setInterval(muatDaftar, 15000);
    return () => clearInterval(timer);
  }, [masuk, muatDaftar]);

  async function buatKontak(e: React.FormEvent) {
    e.preventDefault();
    if (!nomor.trim()) return;
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil("/api/contacts", {
        method: "POST",
        body: JSON.stringify({
          phoneNumber: nomor,
          name: nama || null,
          source: "manual",
          optInBroadcast: optIn,
          labels: labels.split(",").map((l) => l.trim()).filter(Boolean),
        }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Buat kontak gagal (${res.status}).`);
        return;
      }
      setNomor("");
      setNama("");
      setLabels("");
      setOptIn(false);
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
        <h1>Kontak — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/inbox">Inbox</a> • <a href="/pipeline">Pipeline</a> • <a href="/templates">Template</a> •{" "}
          <a href="/broadcasts">Broadcast</a> •{" "}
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
        <input value={cari} onChange={(e) => setCari(e.target.value)} placeholder="Cari nama / nomor" />
        <input value={filterLabel} onChange={(e) => setFilterLabel(e.target.value)} placeholder="Filter label" />
        <button type="button" onClick={() => void muatDaftar()}>
          Muat ulang
        </button>
      </div>

      <div className="inbox-badan">
        <aside className="inbox-daftar">
          {daftar.length === 0 && <p className="inbox-kosong">Belum ada kontak.</p>}
          {daftar.map((k) => (
            <button
              type="button"
              key={k.id}
              className={terpilih?.contact.id === k.id ? "inbox-item aktif" : "inbox-item"}
              onClick={() => void muatDetail(k.id)}
            >
              <strong>{k.name ?? k.phoneNumber}</strong>
              <span>{k.phoneNumber}</span>
              <small>
                {k.conversationCount} chat • {k.dealCount} deal
                {k.labels.map((l) => ` • ${l}`).join("")}
                {k.optInBroadcast ? " • opt-in" : ""}
              </small>
            </button>
          ))}
        </aside>

        <section className="inbox-detail">
          {!terpilih && <p className="inbox-kosong">Pilih kontak di sebelah kiri.</p>}
          {terpilih && (
            <>
              <div className="inbox-detail-header">
                <h2>
                  {terpilih.contact.name ?? terpilih.contact.phoneNumber} <small>({terpilih.contact.phoneNumber})</small>
                </h2>
                <p>
                  Sumber: {terpilih.contact.source} • Opt-in broadcast: {terpilih.contact.optInBroadcast ? "ya" : "tidak"} • Label:{" "}
                  {terpilih.contact.labels.length > 0 ? terpilih.contact.labels.join(", ") : "—"}
                </p>
                <div className="inbox-aksi">
                  <button
                    type="button"
                    onClick={async () => {
                      const res = await panggil(`/api/contacts/${terpilih.contact.id}`, { method: "DELETE" });
                      if (res.ok) {
                        setTerpilih(null);
                        await muatDaftar();
                      } else {
                        setPesan("Hapus kontak gagal.");
                      }
                    }}
                  >
                    Hapus kontak
                  </button>
                </div>
              </div>

              <h3>Kartu deal</h3>
              {terpilih.deals.length === 0 && <p>Belum ada deal.</p>}
              {terpilih.deals.map((d) => (
                <p key={d.id}>
                  <strong>{d.title}</strong> — {d.stageName} • Rp{d.value.toLocaleString("id-ID")}
                </p>
              ))}

              <h3>Riwayat chat</h3>
              {terpilih.conversations.length === 0 && <p>Belum ada percakapan.</p>}
              {terpilih.conversations.map((c) => (
                <div key={c.id} className="inbox-pesan">
                  <p>
                    <strong>{c.status}</strong>
                  </p>
                  {c.messages.map((m) => (
                    <div key={m.id} className={m.direction === "Out" ? "pesan keluar" : "pesan masuk"}>
                      <span>{m.body}</span>
                      <small>
                        {m.direction === "Out" ? "Anda/agent" : "Pelanggan"} • {new Date(m.sentAt).toLocaleString("id-ID")}
                      </small>
                    </div>
                  ))}
                </div>
              ))}
            </>
          )}
        </section>
      </div>

      <section className="inbox-detail">
        <h2>Buat kontak baru</h2>
        <form onSubmit={buatKontak} className="inbox-bawah">
          <input value={nomor} onChange={(e) => setNomor(e.target.value)} placeholder="Nomor WhatsApp, mis. +62 812-..." maxLength={30} />
          <input value={nama} onChange={(e) => setNama(e.target.value)} placeholder="Nama (opsional)" maxLength={200} />
          <input value={labels} onChange={(e) => setLabels(e.target.value)} placeholder="Label, pisah koma (opsional)" />
          <label>
            <input type="checkbox" checked={optIn} onChange={(e) => setOptIn(e.target.checked)} /> Opt-in broadcast
          </label>
          <button type="submit" disabled={sibuk || !nomor.trim()}>
            {sibuk ? "Menyimpan..." : "Buat kontak"}
          </button>
        </form>
        {pesan && <p className="pesan">{pesan}</p>}
      </section>
    </main>
  );
}
