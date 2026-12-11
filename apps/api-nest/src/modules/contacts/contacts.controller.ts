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
  Query,
  UseGuards,
} from '@nestjs/common';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import type { PagedResult } from '../inbox/inbox.types';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import { ContactsService } from './contacts.service';
import type { ContactDetailDto, ContactListDto } from './contacts.types';
import {
  CreateContactDto,
  ListContactsQueryDto,
  UpdateContactDto,
} from './dto/contacts.dto';

// Kontak Tahap 3 v2: endpoint, permission, dan event sama persis
// dengan ContactsController v1. Perubahan disiarkan sebagai
// ContactChanged lewat gateway /hubs/inbox.
@Controller('contacts')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class ContactsController {
  constructor(
    private readonly contacts: ContactsService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('contacts.read')
  list(
    @Query() query: ListContactsQueryDto,
  ): Promise<PagedResult<ContactListDto>> {
    return this.contacts.list(query);
  }

  @Get(':id')
  @Permissions('contacts.read')
  getById(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<ContactDetailDto> {
    return this.contacts.getDetail(id);
  }

  @Post()
  @Permissions('contacts.manage')
  async create(@Body() dto: CreateContactDto): Promise<ContactDetailDto> {
    const contact = await this.contacts.create(dto);
    this.gateway.emitContactChanged(contact);
    return contact;
  }

  @Put(':id')
  @Permissions('contacts.manage')
  async update(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: UpdateContactDto,
  ): Promise<ContactDetailDto> {
    const contact = await this.contacts.update(id, dto);
    this.gateway.emitContactChanged(contact);
    return contact;
  }

  @Delete(':id')
  @HttpCode(204)
  @Permissions('contacts.manage')
  async remove(@Param('id', ParseUUIDPipe) id: string): Promise<void> {
    await this.contacts.remove(id);
    this.gateway.emitContactChanged({ id, deleted: true });
  }
}
