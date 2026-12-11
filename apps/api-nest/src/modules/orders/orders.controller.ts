import {
  Body,
  Controller,
  Get,
  HttpCode,
  Param,
  ParseUUIDPipe,
  Post,
  Query,
  UseGuards,
} from '@nestjs/common';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import type { PagedResult } from '../inbox/inbox.types';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import { CreateOrderDto, ListOrdersQueryDto } from './dto/orders.dto';
import { OrdersService } from './orders.service';
import type { OrderDto } from './orders.types';

// Order Tahap 4 v2: endpoint dan permission sama dengan
// OrdersController v1; event OrderCreated/OrderUpdated.
@Controller('orders')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class OrdersController {
  constructor(
    private readonly orders: OrdersService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('orders.read')
  list(
    @Query() query: ListOrdersQueryDto,
  ): Promise<PagedResult<OrderDto>> {
    return this.orders.list(query);
  }

  @Get(':id')
  @Permissions('orders.read')
  getById(@Param('id', ParseUUIDPipe) id: string): Promise<OrderDto> {
    return this.orders.getById(id);
  }

  @Post()
  @Permissions('orders.manage')
  async create(@Body() dto: CreateOrderDto): Promise<OrderDto> {
    const order = await this.orders.create(dto);
    this.gateway.emitOrderCreated(order);
    return order;
  }

  @Post(':id/cancel')
  @HttpCode(200)
  @Permissions('orders.manage')
  async cancel(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<OrderDto> {
    const order = await this.orders.cancel(id);
    this.gateway.emitOrderUpdated(order);
    return order;
  }
}
