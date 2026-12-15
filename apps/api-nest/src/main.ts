import { ValidationPipe } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { NestFactory } from '@nestjs/core';
import { AppModule } from './app.module';

async function bootstrap(): Promise<void> {
  // rawBody: signature webhook WhatsApp dihitung dari body mentah.
  const app = await NestFactory.create(AppModule, { rawBody: true });
  // Kontrak API sama dengan v1: semua endpoint di bawah /api.
  app.setGlobalPrefix('api');
  app.useGlobalPipes(
    new ValidationPipe({
      whitelist: true,
      forbidNonWhitelisted: true,
      transform: true,
    }),
  );
  // CORS sama seperti v1: hanya origin eksplisit dari
  // CORS_ALLOWED_ORIGINS (pisahkan koma), bukan wildcard.
  const corsOrigins = (process.env.CORS_ALLOWED_ORIGINS ??
    'http://localhost:3000,http://localhost:3001')
    .split(',')
    .map((origin) => origin.trim())
    .filter(Boolean);
  app.enableCors({ origin: corsOrigins, credentials: true });

  const config = app.get(ConfigService);
  const port = config.get<number>('port') ?? 5001;
  await app.listen(port);
}

void bootstrap();
