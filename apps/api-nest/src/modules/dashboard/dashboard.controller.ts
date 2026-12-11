import { Controller, Get, UseGuards } from '@nestjs/common';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import { DashboardService } from './dashboard.service';
import type { DashboardSummaryDto } from './dashboard.types';

// Dashboard ringkasan Tahap 7 v2: GET /api/dashboard/summary,
// permission dashboard.read, sama dengan DashboardController v1.
@Controller('dashboard')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class DashboardController {
  constructor(private readonly dashboard: DashboardService) {}

  @Get('summary')
  @Permissions('dashboard.read')
  summary(): Promise<DashboardSummaryDto> {
    return this.dashboard.summary();
  }
}
