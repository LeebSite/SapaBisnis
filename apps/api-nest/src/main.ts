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
  app.enableCors();

  const config = app.get(ConfigService);
  const port = config.get<number>('port') ?? 5001;
  await app.listen(port);
}

void bootstrap();
