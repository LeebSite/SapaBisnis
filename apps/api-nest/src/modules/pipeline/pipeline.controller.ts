import {
  Body,
  Controller,
  Delete,
  Get,
  HttpCode,
  Param,
  ParseUUIDPipe,
  Post,
  Put,
  UseGuards,
} from '@nestjs/common';
import type { AuthenticatedUser } from '../auth/auth.types';
import { CurrentUser } from '../auth/decorators/current-user.decorator';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import {
  CreateDealDto,
  CreateStageDto,
  MoveDealDto,
  ReorderStagesDto,
  UpdateDealDto,
  UpdateStageDto,
} from './dto/pipeline.dto';
import { PipelineService } from './pipeline.service';
import type {
  BoardDto,
  DealDetailDto,
  PipelineStageDto,
} from './pipeline.types';

// Pipeline Tahap 3 v2: endpoint, permission, dan event sama persis
// dengan PipelineController v1 (DealCreated/DealUpdated/DealMoved/
// PipelineStageChanged lewat gateway /hubs/inbox).
@Controller('pipeline')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class PipelineController {
  constructor(
    private readonly pipeline: PipelineService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get('board')
  @Permissions('pipeline.read')
  board(): Promise<BoardDto> {
    return this.pipeline.board();
  }

  @Get('deals/:id')
  @Permissions('pipeline.read')
  getDeal(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<DealDetailDto> {
    return this.pipeline.getDeal(id);
  }

  @Post('stages')
  @Permissions('pipeline.manage')
  async createStage(
    @Body() dto: CreateStageDto,
  ): Promise<PipelineStageDto> {
    const stage = await this.pipeline.createStage(dto);
    this.gateway.emitPipelineStageChanged(stage);
    return stage;
  }

  @Put('stages/:id')
  @Permissions('pipeline.manage')
  async updateStage(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: UpdateStageDto,
  ): Promise<PipelineStageDto> {
    const stage = await this.pipeline.updateStage(id, dto);
    this.gateway.emitPipelineStageChanged(stage);
    return stage;
  }

  @Delete('stages/:id')
  @HttpCode(204)
  @Permissions('pipeline.manage')
  async deleteStage(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<void> {
    await this.pipeline.deleteStage(id);
    this.gateway.emitPipelineStageChanged({ id, deleted: true });
  }

  @Post('stages/reorder')
  @HttpCode(200)
  @Permissions('pipeline.manage')
  async reorderStages(
    @Body() dto: ReorderStagesDto,
  ): Promise<BoardDto> {
    const board = await this.pipeline.reorderStages(dto.stageIds);
    this.gateway.emitPipelineStageChanged({ reordered: dto.stageIds });
    return board;
  }

  @Post('deals')
  @Permissions('pipeline.manage')
  async createDeal(
    @Body() dto: CreateDealDto,
    @CurrentUser() user: AuthenticatedUser,
  ): Promise<DealDetailDto> {
    const deal = await this.pipeline.createDeal(dto, user.id);
    this.gateway.emitDealCreated(deal);
    return deal;
  }

  @Put('deals/:id')
  @Permissions('pipeline.manage')
  async updateDeal(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: UpdateDealDto,
  ): Promise<DealDetailDto> {
    const deal = await this.pipeline.updateDeal(id, dto);
    this.gateway.emitDealUpdated(deal);
    return deal;
  }

  @Delete('deals/:id')
  @HttpCode(204)
  @Permissions('pipeline.manage')
  async deleteDeal(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<void> {
    await this.pipeline.deleteDeal(id);
    this.gateway.emitDealUpdated({ id, deleted: true });
  }

  @Post('deals/:id/move')
  @HttpCode(200)
  @Permissions('pipeline.manage')
  async moveDeal(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: MoveDealDto,
    @CurrentUser() user: AuthenticatedUser,
  ): Promise<DealDetailDto> {
    const deal = await this.pipeline.moveDeal(id, dto, user.id);
    this.gateway.emitDealMoved(deal);
    return deal;
  }
}
