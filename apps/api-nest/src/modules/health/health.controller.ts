import { Controller, Get } from '@nestjs/common';

@Controller('health')
export class HealthController {
  @Get()
  check(): { status: string; service: string; version: string } {
    return {
      status: 'ok',
      service: 'sapabisnis-api-nest',
      version: '0.1.0',
    };
  }
}
