# SapaBisnis v2 — API NestJS
FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci --no-audit --no-fund
COPY prisma ./prisma
RUN npx prisma generate
COPY tsconfig*.json nest-cli.json ./
COPY src ./src
# Seed dikompilasi ke JS di tahap build: image runtime tidak punya
# ts-node maupun folder src (keduanya ter-prune/tidak disalin), jadi
# "prisma db seed" lama selalu gagal dan API tidak pernah start.
# --noCheck meniru ts-node --transpile-only yang dipakai di development.
RUN npm run build \
 && npx tsc prisma/seed.ts --outDir dist-seed --module commonjs \
      --target es2022 --moduleResolution node --esModuleInterop \
      --skipLibCheck --noCheck \
 && npm prune --omit=dev

FROM node:22-alpine AS runtime
WORKDIR /app
ENV NODE_ENV=production
COPY --from=build --chown=node:node /app/node_modules ./node_modules
COPY --from=build --chown=node:node /app/dist ./dist
COPY --from=build --chown=node:node /app/dist-seed ./dist-seed
COPY --from=build --chown=node:node /app/prisma ./prisma
COPY --chown=node:node package.json ./
USER node
EXPOSE 5001
# Migrasi + seed dijalankan saat container start agar database baru
# langsung siap; keduanya idempotent.
CMD ["sh", "-c", "npx prisma migrate deploy && node dist-seed/prisma/seed.js && node dist/main.js"]
