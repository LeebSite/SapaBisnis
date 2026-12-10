"use client";

import { useCallback, useEffect, useState } from "react";

// Inbox Tim minimal Tahap 2: daftar percakapan + detail + kirim balasan,
// assign ke diri sendiri, ubah status, label, dan catatan internal.
// Daftar diperbarui otomatis tiap 15 detik; client SignalR realtime
// (@microsoft/signalr) menyusul — API sudah menyiarkan perubahannya
// lewat hub /hubs/inbox (lihat docs/PANDUAN_INBOX.md).
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type Pesan = {
  id: string;
  direction: string;
  sender: string;
  body: string;
  sentByUserId: string | null;
  sentAt: string;
};

type Catatan = {
  id: string;
  body: string;
  createdBy: string | null;
  createdAt: string;
};

type PercakapanRingkasan = {
  id: string;
  contactName: string | null;
  phoneNumber: string;
  status: string;
  aiEnabled: boolean;
  assignedAgentName: string | null;
  lastMessageAt: string | null;
  lastMessageBody: string | null;
  unreadCount: number;
  labels: string[];
};

type PercakapanDetail = {
  id: string;
  contactName: string | null;
  phoneNumber: string;
  status: string;
  aiEnabled: boolean;
  assignedAgentId: string | null;
  assignedAgentName: string | null;
  labels: string[];
  notes: Catatan[];
  messages: Pesan[];
};

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

export default function HalamanInbox() {
  const [masuk, setMasuk] = useState(false);
  const [daftar, setDaftar] = useState<PercakapanRingkasan[]>([]);
  const [filterStatus, setFilterStatus] = useState("");
  const [terpilih, setTerpilih] = useState<PercakapanDetail | null>(null);
  const [idSaya, setIdSaya] = useState("");
  const [balasan, setBalasan] = useState("");
  const [labelBaru, setLabelBaru] = useState("");
  const [catatanBaru, setCatatanBaru] = useState("");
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
      const query = filterStatus ? `?status=${filterStatus}&pageSize=20` : "?pageSize=20";
      const res = await panggil(`/api/inbox${query}`);
      const data = await res.json().catch(() => null);
      if (res.ok) setDaftar(data?.items ?? []);
    } catch {
      // Biarkan daftar lama tampil; tombol Muat ulang bisa dicoba lagi.
    }
  }, [filterStatus]);

  const muatDetail = useCallback(async (id: string) => {
    const res = await panggil(`/api/inbox/${id}`);
    const data = await res.json().catch(() => null);
    if (res.ok) setTerpilih(data);
  }, []);

  useEffect(() => {
    if (!token()) {
      window.location.href = "/";
      return;
    }
    setMasuk(true);
    panggil("/api/users/me")
      .then((r) => r.json())
      .then((d) => setIdSaya(d?.id ?? ""))
      .catch(() => undefined);
  }, []);

  useEffect(() => {
    if (!masuk) return;
    void muatDaftar();
    const timer = setInterval(muatDaftar, 15000);
    return () => clearInterval(timer);
  }, [masuk, muatDaftar]);

  async function kirimBalasan(e: React.FormEvent) {
    e.preventDefault();
    if (!terpilih || !balasan.trim()) return;
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil(`/api/inbox/${terpilih.id}/reply`, {
        method: "POST",
        body: JSON.stringify({ body: balasan }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Balasan gagal (${res.status}).`);
        return;
      }
      setBalasan("");
      await muatDetail(terpilih.id);
      await muatDaftar();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    } finally {
      setSibuk(false);
    }
  }

  async function aksi(path: string, body: unknown, sukses?: () => Promise<void>) {
    setPesan("");
    try {
      const res = await panggil(`/api/inbox/${terpilih!.id}${path}`, {
        method: "POST",
        body: JSON.stringify(body),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Aksi gagal (${res.status}).`);
        return;
      }
      if (sukses) await sukses();
      await muatDetail(terpilih!.id);
      await muatDaftar();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    }
  }

  if (!masuk) return null;

  return (
    <main className="inbox">
      <header className="inbox-header">
        <h1>Inbox — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/pipeline">Pipeline</a> • <a href="/contacts">Kontak</a> • <a href="/catalog">Katalog</a> •{" "}
          <a href="/orders">Order &amp; Booking</a> • <a href="/templates">Template</a> •{" "}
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

      <div className="inbox-badan">
        <aside className="inbox-daftar">
          <div className="inbox-filter">
            <select value={filterStatus} onChange={(e) => setFilterStatus(e.target.value)}>
              <option value="">Semua status</option>
              <option value="Open">Open</option>
              <option value="Pending">Pending</option>
              <option value="Resolved">Resolved</option>
            </select>
            <button type="button" onClick={() => void muatDaftar()}>
              Muat ulang
            </button>
          </div>
          {daftar.length === 0 && <p className="inbox-kosong">Belum ada percakapan.</p>}
          {daftar.map((p) => (
            <button
              type="button"
              key={p.id}
              className={terpilih?.id === p.id ? "inbox-item aktif" : "inbox-item"}
              onClick={() => void muatDetail(p.id)}
            >
              <strong>
                {p.contactName ?? p.phoneNumber}
                {p.unreadCount > 0 ? ` (${p.unreadCount})` : ""}
              </strong>
              <span>{p.lastMessageBody ?? "—"}</span>
              <small>
                {p.status}
                {p.aiEnabled ? " • AI aktif" : " • AI mati"}
                {p.assignedAgentName ? ` • ${p.assignedAgentName}` : " • belum di-assign"}
                {p.labels.map((l) => ` • ${l}`).join("")}
              </small>
            </button>
          ))}
        </aside>

        <section className="inbox-detail">
          {!terpilih && <p className="inbox-kosong">Pilih percakapan di sebelah kiri.</p>}
          {terpilih && (
            <>
              <div className="inbox-detail-header">
                <h2>
                  {terpilih.contactName ?? terpilih.phoneNumber} <small>({terpilih.phoneNumber})</small>
                </h2>
                <p>
                  Status: <strong>{terpilih.status}</strong> • Penanggung jawab:{" "}
                  <strong>{terpilih.assignedAgentName ?? "belum di-assign"}</strong> • AI:{" "}
                  <strong>{terpilih.aiEnabled ? "aktif" : "mati"}</strong>
                </p>
                <div className="inbox-aksi">
                  <button
                    type="button"
                    onClick={() => void aksi("/ai", { aiEnabled: !terpilih.aiEnabled })}
                  >
                    {terpilih.aiEnabled ? "Matikan AI" : "Nyalakan AI"}
                  </button>
                  {terpilih.aiEnabled && (
                    <button type="button" onClick={() => void aksi("/handoff", { reason: null })}>
                      Serahkan ke manusia
                    </button>
                  )}
                  <button
                    type="button"
                    onClick={() => void aksi("/assign", { agentId: idSaya || null })}
                    disabled={!idSaya}
                  >
                    Ambil percakapan ini
                  </button>
                  <button type="button" onClick={() => void aksi("/assign", { agentId: null })}>
                    Lepas assign
                  </button>
                  {(["Open", "Pending", "Resolved"] as const).map((s) => (
                    <button
                      key={s}
                      type="button"
                      disabled={terpilih.status === s}
                      onClick={() => void aksi("/status", { status: s })}
                    >
                      {s}
                    </button>
                  ))}
                </div>
                <p className="inbox-label">
                  Label: {terpilih.labels.length > 0 ? terpilih.labels.join(", ") : "—"}
                </p>
              </div>

              <div className="inbox-pesan">
                {terpilih.messages.map((m) => (
                  <div key={m.id} className={m.direction === "Out" ? "pesan keluar" : "pesan masuk"}>
                    <span>{m.body}</span>
                    <small>
                      {m.sender === "Ai" ? "AI" : m.direction === "Out" ? "Anda/agent" : "Pelanggan"} •{" "}
                      {new Date(m.sentAt).toLocaleString("id-ID")}
                    </small>
                  </div>
                ))}
              </div>

              <form onSubmit={kirimBalasan} className="inbox-balas">
                <input
                  value={balasan}
                  onChange={(e) => setBalasan(e.target.value)}
                  placeholder="Tulis balasan..."
                  maxLength={4000}
                />
                <button type="submit" disabled={sibuk || !balasan.trim()}>
                  {sibuk ? "Mengirim..." : "Kirim"}
                </button>
              </form>

              <div className="inbox-bawah">
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    if (!labelBaru.trim()) return;
                    void aksi("/labels", { label: labelBaru }, async () => setLabelBaru(""));
                  }}
                >
                  <input
                    value={labelBaru}
                    onChange={(e) => setLabelBaru(e.target.value)}
                    placeholder="Label baru, mis. vip"
                    maxLength={50}
                  />
                  <button type="submit">Tambah label</button>
                </form>
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    if (!catatanBaru.trim()) return;
                    void aksi("/notes", { body: catatanBaru }, async () => setCatatanBaru(""));
                  }}
                >
                  <input
                    value={catatanBaru}
                    onChange={(e) => setCatatanBaru(e.target.value)}
                    placeholder="Catatan internal (tidak dikirim ke pelanggan)"
                    maxLength={2000}
                  />
                  <button type="submit">Simpan catatan</button>
                </form>
              </div>

              {terpilih.notes.length > 0 && (
                <div className="inbox-catatan">
                  <h3>Catatan internal</h3>
                  {terpilih.notes.map((n) => (
                    <p key={n.id}>
                      <strong>{n.createdBy ?? "Agent"}:</strong> {n.body}{" "}
                      <small>({new Date(n.createdAt).toLocaleString("id-ID")})</small>
                    </p>
                  ))}
                </div>
              )}
              {pesan && <p className="pesan">{pesan}</p>}
            </>
          )}
        </section>
      </div>
    </main>
  );
}
