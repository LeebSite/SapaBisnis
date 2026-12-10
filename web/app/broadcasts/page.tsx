"use client";

import { useCallback, useEffect, useState } from "react";

// Broadcast Tahap 6: daftar broadcast + buat dari template aktif +
// kirim ke kontak opt-in + detail status kirim per kontak.
// Pengiriman berjalan lewat antrean Hangfire; halaman ini memperbarui
// status otomatis tiap 15 detik selama ada broadcast yang Sending.
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type Template = { id: string; name: string; isActive: boolean };
type Penerima = {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  renderedBody: string;
  status: string;
  errorMessage: string | null;
  sentAt: string | null;
};
type Broadcast = {
  id: string;
  messageTemplateId: string;
  templateName: string;
  status: string;
  targetLabel: string | null;
  totalRecipients: number;
  sentCount: number;
  failedCount: number;
  sentAt: string | null;
  createdAt: string;
  recipients?: Penerima[];
};

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

export default function HalamanBroadcast() {
  const [masuk, setMasuk] = useState(false);
  const [daftar, setDaftar] = useState<Broadcast[]>([]);
  const [template, setTemplate] = useState<Template[]>([]);
  const [templateId, setTemplateId] = useState("");
  const [labelTarget, setLabelTarget] = useState("");
  const [terpilih, setTerpilih] = useState<Broadcast | null>(null);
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
      const res = await panggil("/api/broadcasts?pageSize=20");
      const data = await res.json().catch(() => null);
      if (res.ok) setDaftar(data?.items ?? []);
    } catch {
      // Biarkan daftar lama tampil.
    }
  }, []);

  const muatTemplate = useCallback(async () => {
    try {
      const res = await panggil("/api/templates?activeOnly=true&pageSize=100");
      const data = await res.json().catch(() => null);
      if (res.ok) setTemplate(data?.items ?? []);
    } catch {
      // Pilihan template kosong bila API tidak terjangkau.
    }
  }, []);

  const muatDetail = useCallback(async (id: string) => {
    const res = await panggil(`/api/broadcasts/${id}`);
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
    void muatTemplate();
    const timer = setInterval(muatDaftar, 15000);
    return () => clearInterval(timer);
  }, [masuk, muatDaftar, muatTemplate]);

  useEffect(() => {
    if (!terpilih) return;
    if (terpilih.status !== "Sending") return;
    const timer = setInterval(() => void muatDetail(terpilih.id), 15000);
    return () => clearInterval(timer);
  }, [terpilih, muatDetail]);

  async function buat(e: React.FormEvent) {
    e.preventDefault();
    if (!templateId) return;
    setSibuk(true);
    setPesan("");
    try {
      const res = await panggil("/api/broadcasts", {
        method: "POST",
        body: JSON.stringify({ messageTemplateId: templateId, targetLabel: labelTarget.trim() || null }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Buat broadcast gagal (${res.status}).`);
        return;
      }
      setLabelTarget("");
      await muatDaftar();
      setPesan(`Broadcast dibuat untuk ${data?.totalRecipients ?? 0} kontak opt-in. Tekan Kirim untuk mulai mengirim.`);
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    } finally {
      setSibuk(false);
    }
  }

  async function aksiBroadcast(id: string, aksi: "send" | "cancel") {
    setPesan("");
    try {
      const res = await panggil(`/api/broadcasts/${id}/${aksi}`, { method: "POST" });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Aksi broadcast gagal (${res.status}).`);
        return;
      }
      await muatDaftar();
      await muatDetail(id);
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    }
  }

  if (!masuk) return null;

  return (
    <main className="inbox">
      <header className="inbox-header">
        <h1>Broadcast — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/inbox">Inbox</a> • <a href="/templates">Template</a> • <a href="/contacts">Kontak</a> •{" "}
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

      <form onSubmit={buat} className="inbox-bawah">
        <h2>Broadcast baru</h2>
        <select value={templateId} onChange={(e) => setTemplateId(e.target.value)}>
          <option value="">Pilih template aktif...</option>
          {template.map((t) => (
            <option key={t.id} value={t.id}>
              {t.name}
            </option>
          ))}
        </select>
        <input
          value={labelTarget}
          onChange={(e) => setLabelTarget(e.target.value)}
          placeholder="Label target (kosong = semua kontak opt-in)"
          maxLength={100}
        />
        <button type="submit" disabled={sibuk || !templateId}>
          {sibuk ? "Membuat..." : "Buat broadcast (draft)"}
        </button>
        <p className="catatan">
          Hanya kontak yang opt-in broadcast yang menerima pesan. Laju kirim dibatasi (20 pesan/menit) supaya nomor tidak
          dibatasi Meta.
        </p>
      </form>

      {pesan && <p className="pesan">{pesan}</p>}

      {daftar.length === 0 && <p className="inbox-kosong">Belum ada broadcast.</p>}
      {daftar.map((b) => (
        <div key={b.id} className="inbox-item">
          <strong>
            {b.templateName} — {b.status}
          </strong>
          <span>
            Target: {b.targetLabel ?? "semua opt-in"} • Penerima: {b.totalRecipients} • Terkirim: {b.sentCount} • Gagal:{" "}
            {b.failedCount}
          </span>
          <small>{new Date(b.createdAt).toLocaleString("id-ID")}</small>
          <div className="inbox-aksi">
            <button type="button" onClick={() => void muatDetail(b.id)}>
              Detail
            </button>
            {b.status === "Draft" && (
              <>
                <button type="button" onClick={() => void aksiBroadcast(b.id, "send")}>
                  Kirim
                </button>
                <button type="button" onClick={() => void aksiBroadcast(b.id, "cancel")}>
                  Batalkan
                </button>
              </>
            )}
          </div>
        </div>
      ))}

      {terpilih && terpilih.recipients && (
        <section>
          <h2>
            Detail: {terpilih.templateName} — {terpilih.status}
          </h2>
          {terpilih.recipients.length === 0 && <p className="inbox-kosong">Belum ada penerima.</p>}
          {terpilih.recipients.map((r) => (
            <div key={r.id} className="inbox-item">
              <strong>
                {r.contactName ?? r.phoneNumber} — {r.status}
              </strong>
              <span>{r.renderedBody}</span>
              <small>
                {r.phoneNumber}
                {r.sentAt ? ` • terkirim ${new Date(r.sentAt).toLocaleString("id-ID")}` : ""}
                {r.errorMessage ? ` • gagal: ${r.errorMessage}` : ""}
              </small>
            </div>
          ))}
        </section>
      )}
    </main>
  );
}
