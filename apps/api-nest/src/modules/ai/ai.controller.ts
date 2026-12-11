import {
  Body,
  Controller,
  HttpCode,
  Param,
  ParseUUIDPipe,
  Post,
  UseGuards,
} from '@nestjs/common';
import { IsBoolean, IsOptional, IsString, MaxLength } from 'class-validator';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import type { ConversationDetailDto } from '../inbox/inbox.types';
import { AiAgentService } from './ai-agent.service';

export class SetAiDto {
  @IsBoolean()
  aiEnabled!: boolean;
}

export class HandoffDto {
  @IsOptional()
  @IsString()
  @MaxLength(500)
  reason?: string;
}

// Saklar AI dan handoff manual Tahap 6 v2, endpoint sama dengan v1:
// POST /api/inbox/{id}/ai dan POST /api/inbox/{id}/handoff,
// permission ai.manage (hanya Admin dari seed).
@Controller('inbox')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class AiController {
  constructor(private readonly ai: AiAgentService) {}

  @Post(':id/ai')
  @HttpCode(200)
  @Permissions('ai.manage')
  setAi(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: SetAiDto,
  ): Promise<ConversationDetailDto> {
    return this.ai.setConversationAi(id, dto.aiEnabled);
  }

  @Post(':id/handoff')
  @HttpCode(200)
  @Permissions('ai.manage')
  handoff(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: HandoffDto,
  ): Promise<ConversationDetailDto> {
    return this.ai.handoff(id, dto.reason);
  }
}
