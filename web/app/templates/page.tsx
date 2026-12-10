"use client";

import { useCallback, useEffect, useState } from "react";

// Template pesan Tahap 6: daftar template + buat/ubah/hapus.
// Placeholder yang didukung isi template: {{nama}} dan {{nomor}}.
// Template dipakai broadcast (halaman /broadcasts) dan balasan cepat.
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

type Template = {
  id: string;
  name: string;
  category: string;
  body: string;
  language: string;
  metaTemplateName: string | null;
  isActive: boolean;
  createdAt: string;
};

function token() {
  return localStorage.getItem("sapabisnis_token") ?? "";
}

export default function HalamanTemplate() {
  const [masuk, setMasuk] = useState(false);
  const [daftar, setDaftar] = useState<Template[]>([]);
  const [cari, setCari] = useState("");
  const [hanyaAktif, setHanyaAktif] = useState(false);
  const [nama, setNama] = useState("");
  const [kategori, setKategori] = useState("utility");
  const [isi, setIsi] = useState("");
  const [bahasa, setBahasa] = useState("id");
  const [namaMeta, setNamaMeta] = useState("");
  const [aktif, setAktif] = useState(true);
  const [editId, setEditId] = useState("");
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
      if (hanyaAktif) query.set("activeOnly", "true");
      const res = await panggil(`/api/templates?${query.toString()}`);
      const data = await res.json().catch(() => null);
      if (res.ok) setDaftar(data?.items ?? []);
    } catch {
      // Biarkan daftar lama tampil; tombol Muat ulang bisa dicoba lagi.
    }
  }, [cari, hanyaAktif]);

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
  }, [masuk, muatDaftar]);

  function isiForm(t: Template) {
    setEditId(t.id);
    setNama(t.name);
    setKategori(t.category);
    setIsi(t.body);
    setBahasa(t.language);
    setNamaMeta(t.metaTemplateName ?? "");
    setAktif(t.isActive);
    setPesan("");
  }

  function kosongkanForm() {
    setEditId("");
    setNama("");
    setKategori("utility");
    setIsi("");
    setBahasa("id");
    setNamaMeta("");
    setAktif(true);
  }

  async function simpan(e: React.FormEvent) {
    e.preventDefault();
    if (!nama.trim() || !isi.trim()) return;
    setSibuk(true);
    setPesan("");
    try {
      const body = JSON.stringify({
        name: nama.trim(),
        category: kategori,
        body: isi.trim(),
        language: bahasa.trim() || "id",
        metaTemplateName: namaMeta.trim() || null,
        isActive: aktif,
      });
      const res = editId
        ? await panggil(`/api/templates/${editId}`, { method: "PUT", body })
        : await panggil("/api/templates", { method: "POST", body });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Simpan template gagal (${res.status}).`);
        return;
      }
      kosongkanForm();
      await muatDaftar();
      setPesan(editId ? "Template diubah." : "Template dibuat.");
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    } finally {
      setSibuk(false);
    }
  }

  async function hapus(id: string, namaTemplate: string) {
    if (!window.confirm(`Hapus template "${namaTemplate}"?`)) return;
    setPesan("");
    try {
      const res = await panggil(`/api/templates/${id}`, { method: "DELETE" });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Hapus template gagal (${res.status}).`);
        return;
      }
      if (editId === id) kosongkanForm();
      await muatDaftar();
    } catch {
      setPesan("Tidak bisa menghubungi API.");
    }
  }

  if (!masuk) return null;

  return (
    <main className="inbox">
      <header className="inbox-header">
        <h1>Template Pesan — SapaBisnis</h1>
        <span>
          <a href="/dashboard">Dashboard</a> • <a href="/inbox">Inbox</a> • <a href="/broadcasts">Broadcast</a> • <a href="/catalog">Katalog</a> •{" "}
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
        <input value={cari} onChange={(e) => setCari(e.target.value)} placeholder="Cari template" />
        <label>
          <input type="checkbox" checked={hanyaAktif} onChange={(e) => setHanyaAktif(e.target.checked)} /> Hanya aktif
        </label>
        <button type="button" onClick={() => void muatDaftar()}>
          Muat ulang
        </button>
      </div>

      <form onSubmit={simpan} className="inbox-bawah">
        <h2>{editId ? "Ubah template" : "Template baru"}</h2>
        <input value={nama} onChange={(e) => setNama(e.target.value)} placeholder="Nama template, mis. Promo Akhir Pekan" maxLength={100} />
        <select value={kategori} onChange={(e) => setKategori(e.target.value)}>
          <option value="utility">utility (info/order)</option>
          <option value="marketing">marketing (promo)</option>
        </select>
        <textarea
          value={isi}
          onChange={(e) => setIsi(e.target.value)}
          placeholder={"Isi pesan. Placeholder: {{nama}} dan {{nomor}}. Contoh: Halo {{nama}}, ada promo akhir pekan!"}
          maxLength={4000}
          rows={4}
        />
        <input value={bahasa} onChange={(e) => setBahasa(e.target.value)} placeholder="Bahasa (id)" maxLength={10} />
        <input
          value={namaMeta}
          onChange={(e) => setNamaMeta(e.target.value)}
          placeholder="Nama template Meta (bila sudah disetujui, boleh kosong)"
          maxLength={100}
        />
        <label>
          <input type="checkbox" checked={aktif} onChange={(e) => setAktif(e.target.checked)} /> Aktif (muncul di pilihan broadcast)
        </label>
        <button type="submit" disabled={sibuk || !nama.trim() || !isi.trim()}>
          {sibuk ? "Menyimpan..." : editId ? "Simpan perubahan" : "Buat template"}
        </button>
        {editId && (
          <button type="button" onClick={kosongkanForm}>
            Batal ubah
          </button>
        )}
      </form>

      {pesan && <p className="pesan">{pesan}</p>}

      {daftar.length === 0 && <p className="inbox-kosong">Belum ada template.</p>}
      {daftar.map((t) => (
        <div key={t.id} className="inbox-item">
          <strong>
            {t.name} {t.isActive ? "" : "(nonaktif)"}
          </strong>
          <span>{t.body}</span>
          <small>
            {t.category} • {t.language}
            {t.metaTemplateName ? ` • Meta: ${t.metaTemplateName}` : ""}
          </small>
          <div className="inbox-aksi">
            <button type="button" onClick={() => isiForm(t)}>
              Ubah
            </button>
            <button type="button" onClick={() => void hapus(t.id, t.name)}>
              Hapus
            </button>
          </div>
        </div>
      ))}
    </main>
  );
}
