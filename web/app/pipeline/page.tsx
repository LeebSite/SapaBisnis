"use client";

import { useCallback, useEffect, useState } from "react";

// Papan kanban minimal Tahap 3: kolom per tahap pipeline + kartu deal.
// Pindah kartu, buat kartu, dan ubah tahap — papan diperbarui otomatis
// tiap 15 detik; siaran SignalR realtime menyusul (API sudah menyiarkan
// DealCreated / DealMoved / PipelineStageChanged lewat hub /hubs/inbox).
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type Kartu = {
  id: string;
  contactId: string;
  contactName: string | null;
  contactPhone: string;
  pipelineStageId: string;
  stageName: string;
  title: string;
  value: number;
  notes: string | null;
  position: number;
};

type Kolom = {
  stageId: string;
  stageName: string;
  sortOrder: number;
  deals: Kartu[];
};

type Riwayat = { id: string; fromStageName: string | null; toStageName: string; createdAt: string };
type DetailKartu = { deal: Kartu; history: Riwayat[] };

type KontakPilihan = { id: string; phoneNumber: string; name: string | null };

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

function rupiah(nilai: number) {
  return new Intl.NumberFormat("id-ID", { style: "currency", currency: "IDR", maximumFractionDigits: 0 }).format(nilai);
}

export default function HalamanPipeline() {
  const [masuk, setMasuk] = useState(false);
  const [kolom, setKolom] = useState<Kolom[]>([]);
  const [kontak, setKontak] = useState<KontakPilihan[]>([]);
  const [terpilih, setTerpilih] = useState<DetailKartu | null>(null);
  const [judul, setJudul] = useState("");
  const [nilai, setNilai] = useState("");
  const [kontakId, setKontakId] = useState("");
  const [tahapId, setTahapId] = useState("");
  const [tahapBaru, setTahapBaru] = useState("");
  const [tahapPindah, setTahapPindah] = useState("");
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

  const muatPapan = useCallback(async () => {
    try {
      const res = await panggil("/api/pipeline/board");
      const data = await res.json().catch(() => null);
      if (res.ok) setKolom(data?.columns ?? []);
    } catch {
      // Biarkan papan lama tampil; tombol Muat ulang bisa dicoba lagi.
    }
  }, []);

  const muatKontak = useCallback(async () => {
    try {
      const res = await panggil("/api/contacts?pageSize=100");
      const data = await res.json().catch(() => null);
      if (res.ok) setKontak(data?.items ?? []);
    } catch {
      // Daftar kontak opsional untuk form buat kartu.
    }
  }, []);

  const muatDetail = useCallback(async (id: string) => {
    const res = await panggil(`/api/pipeline/deals/${id}`);
    const data = await res.json().catch(() => null);
    if (res.ok) setTerpilih(data);
  }, []);

  useEffect(() => {
    if (!token()) {
      window.location.href = "/";
      return;
    }
    setMasuk(true);
    void muatKontak();
  }, [muatKontak]);

  useEffect(() => {
    if (!masuk) return;
    void muatPapan();
    const timer = setInterval(muatPapan, 15000);
    return () => clearInterval(timer);
  }, [masuk, muatPapan]);

  async function aksi(path: string, method: string, body: unknown, sukses?: () => Promise<void>) {
    setPesan("");
    try {
      const res = await panggil(path, { method, body: body === null ? undefined : JSON.stringify(body) });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Aksi gagal (${res.status}).`);
        return;
      }
      if (sukses) await sukses();
      await muatPapan();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    }
  }

  async function buatKartu(e: React.FormEvent) {
    e.preventDefault();
    if (!kontakId || !tahapId || !judul.trim()) return;
    setSibuk(true);
    await aksi(
      "/api/pipeline/deals",
      "POST",
      { contactId: kontakId, pipelineStageId: tahapId, title: judul, value: Number(nilai) || 0, notes: null },
      async () => {
        setJudul("");
        setNilai("");
      },
    );
    setSibuk(false);
  }

  if (!masuk) return null;

  return (
    <main className="inbox">
      <header className="inbox-header">
        <h1>Pipeline — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/inbox">Inbox</a> • <a href="/contacts">Kontak</a> • <a href="/templates">Template</a> •{" "}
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
        <button type="button" onClick={() => void muatPapan()}>
          Muat ulang
        </button>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!tahapBaru.trim()) return;
            void aksi("/api/pipeline/stages", "POST", { name: tahapBaru, sortOrder: null }, async () => setTahapBaru(""));
          }}
        >
          <input value={tahapBaru} onChange={(e) => setTahapBaru(e.target.value)} placeholder="Tahap baru, mis. Negosiasi" maxLength={50} />
          <button type="submit">Tambah tahap</button>
        </form>
      </div>

      <div className="kanban">
        {kolom.length === 0 && <p className="inbox-kosong">Belum ada tahap. Tambah tahap dulu di atas.</p>}
        {kolom.map((k) => (
          <section key={k.stageId} className="kanban-kolom">
            <h2>
              {k.stageName} <small>({k.deals.length})</small>
            </h2>
            {k.deals.map((d) => (
              <button
                type="button"
                key={d.id}
                className={terpilih?.deal.id === d.id ? "kanban-kartu aktif" : "kanban-kartu"}
                onClick={() => {
                  setTahapPindah(d.pipelineStageId);
                  void muatDetail(d.id);
                }}
              >
                <strong>{d.title}</strong>
                <span>{d.contactName ?? d.contactPhone}</span>
                <small>{rupiah(d.value)}</small>
              </button>
            ))}
          </section>
        ))}
      </div>

      {terpilih && (
        <section className="inbox-detail">
          <h2>
            {terpilih.deal.title} <small>({terpilih.deal.stageName})</small>
          </h2>
          <p>
            {terpilih.deal.contactName ?? terpilih.deal.contactPhone} • {rupiah(terpilih.deal.value)}
            {terpilih.deal.notes ? ` • ${terpilih.deal.notes}` : ""}
          </p>
          <div className="inbox-aksi">
            <select value={tahapPindah} onChange={(e) => setTahapPindah(e.target.value)}>
              {kolom.map((k) => (
                <option key={k.stageId} value={k.stageId}>
                  {k.stageName}
                </option>
              ))}
            </select>
            <button
              type="button"
              disabled={!tahapPindah || tahapPindah === terpilih.deal.pipelineStageId}
              onClick={() =>
                void aksi(`/api/pipeline/deals/${terpilih.deal.id}/move`, "POST", { toPipelineStageId: tahapPindah, position: null }, async () =>
                  muatDetail(terpilih.deal.id),
                )
              }
            >
              Pindah kartu
            </button>
            <button
              type="button"
              onClick={() =>
                void aksi(`/api/pipeline/deals/${terpilih.deal.id}`, "DELETE", null, async () => setTerpilih(null))
              }
            >
              Hapus kartu
            </button>
          </div>
          <h3>Riwayat pindah tahap</h3>
          {terpilih.history.length === 0 && <p>Belum pernah pindah tahap.</p>}
          {terpilih.history.map((h) => (
            <p key={h.id}>
              {h.fromStageName ?? "—"} → <strong>{h.toStageName}</strong>{" "}
              <small>({new Date(h.createdAt).toLocaleString("id-ID")})</small>
            </p>
          ))}
        </section>
      )}

      <section className="inbox-detail">
        <h2>Buat kartu baru</h2>
        <form onSubmit={buatKartu} className="inbox-bawah">
          <select value={kontakId} onChange={(e) => setKontakId(e.target.value)}>
            <option value="">Pilih kontak</option>
            {kontak.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name ?? c.phoneNumber} ({c.phoneNumber})
              </option>
            ))}
          </select>
          <select value={tahapId} onChange={(e) => setTahapId(e.target.value)}>
            <option value="">Pilih tahap</option>
            {kolom.map((k) => (
              <option key={k.stageId} value={k.stageId}>
                {k.stageName}
              </option>
            ))}
          </select>
          <input value={judul} onChange={(e) => setJudul(e.target.value)} placeholder="Judul deal, mis. Order baju 2 pcs" maxLength={200} />
          <input value={nilai} onChange={(e) => setNilai(e.target.value)} placeholder="Nilai (Rp)" inputMode="numeric" />
          <button type="submit" disabled={sibuk || !kontakId || !tahapId || !judul.trim()}>
            {sibuk ? "Menyimpan..." : "Buat kartu"}
          </button>
        </form>
        {pesan && <p className="pesan">{pesan}</p>}
      </section>
    </main>
  );
}
