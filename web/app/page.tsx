"use client";

import { useState } from "react";

// Halaman login minimal Tahap 0: memanggil POST /api/auth/login di API.
// Inbox, pipeline, dan dashboard dibangun bertahap mulai Tahap 1-2.
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";

export default function HalamanLogin() {
  const [email, setEmail] = useState("admin@demo.id");
  const [password, setPassword] = useState("");
  const [pesan, setPesan] = useState("");
  const [sibuk, setSibuk] = useState(false);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setPesan("");
    setSibuk(true);
    try {
      const res = await fetch(`${API_URL}/api/auth/login`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email, password }),
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setPesan(data?.message ?? `Login gagal (${res.status}). Periksa API di ${API_URL}.`);
        return;
      }
      // Simpan token untuk halaman inbox (Tahap 2). Token kedaluwarsa 15 menit.
      if (data?.accessToken) {
        localStorage.setItem("sapabisnis_token", data.accessToken);
      }
      window.location.href = "/dashboard";
    } catch {
      setPesan(`Tidak bisa menghubungi API di ${API_URL}. Pastikan docker compose sudah jalan.`);
    } finally {
      setSibuk(false);
    }
  }

  return (
    <main className="bungkus">
      <section className="kartu">
        <h1>SapaBisnis</h1>
        <p className="tagline">WhatsApp CRM untuk UMKM Indonesia</p>
        <form onSubmit={handleSubmit}>
          <label>
            Email
            <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
          </label>
          <label>
            Password
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
              placeholder="Password akun admin"
            />
          </label>
          <button type="submit" disabled={sibuk}>
            {sibuk ? "Memeriksa..." : "Masuk"}
          </button>
        </form>
        {pesan && <p className="pesan">{pesan}</p>}
        <p className="catatan">
          Tahap 2 — setelah masuk, Anda diarahkan ke inbox tim.
        </p>
      </section>
    </main>
  );
}
