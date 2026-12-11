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
import { BookingsService } from './bookings.service';
import type { BookingDto } from './bookings.types';
import { CreateBookingDto, ListBookingsQueryDto } from './dto/bookings.dto';

// Booking Tahap 4 v2: endpoint dan permission sama dengan
// BookingsController v1; event BookingCreated/BookingUpdated.
@Controller('bookings')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class BookingsController {
  constructor(
    private readonly bookings: BookingsService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('bookings.read')
  list(
    @Query() query: ListBookingsQueryDto,
  ): Promise<PagedResult<BookingDto>> {
    return this.bookings.list(query);
  }

  @Get(':id')
  @Permissions('bookings.read')
  getById(@Param('id', ParseUUIDPipe) id: string): Promise<BookingDto> {
    return this.bookings.getById(id);
  }

  @Post()
  @Permissions('bookings.manage')
  async create(@Body() dto: CreateBookingDto): Promise<BookingDto> {
    const booking = await this.bookings.create(dto);
    this.gateway.emitBookingCreated(booking);
    return booking;
  }

  @Post(':id/cancel')
  @HttpCode(200)
  @Permissions('bookings.manage')
  async cancel(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<BookingDto> {
    const booking = await this.bookings.cancel(id);
    this.gateway.emitBookingUpdated(booking);
    return booking;
  }
}
