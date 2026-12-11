import { defineConfig } from 'vitest/config';

// Vitest dipakai (bukan Jest) karena NestJS 12 hanya menyediakan
// modul ESM; Vitest memuatnya secara native.
export default defineConfig({
  test: {
    include: ['src/**/*.spec.ts'],
    environment: 'node',
  },
});
