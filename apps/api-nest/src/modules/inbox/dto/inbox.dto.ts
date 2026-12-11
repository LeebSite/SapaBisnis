import { Transform } from 'class-transformer';
import {
  IsBoolean,
  IsInt,
  IsOptional,
  IsString,
  IsUUID,
  Matches,
  MaxLength,
} from 'class-validator';

// DTO request inbox, batasnya meniru validator v1: balasan maksimal
// 4000 karakter, label 50, catatan internal 2000, semuanya wajib diisi
// (tidak boleh hanya spasi).

export class ListConversationsQueryDto {
  @IsOptional()
  @Transform(({ value }) => Number(value))
  @IsInt()
  page?: number;

  @IsOptional()
  @Transform(({ value }) => Number(value))
  @IsInt()
  pageSize?: number;

  @IsOptional()
  @IsString()
  search?: string;

  // Diterima agar kontrak query sama dengan PaginationParams v1,
  // urutan daftar inbox selalu pesan terakhir terbaru.
  @IsOptional()
  @IsString()
  sortBy?: string;

  @IsOptional()
  @Transform(({ value }) => value === 'true' || value === true)
  @IsBoolean()
  sortDescending?: boolean;

  @IsOptional()
  @IsString()
  status?: string;
}

export class ReplyDto {
  @IsString()
  @Matches(/\S/, { message: 'Isi balasan wajib diisi.' })
  @MaxLength(4000, { message: 'Isi balasan maksimal 4000 karakter.' })
  body!: string;
}

export class AssignDto {
  // null = lepas assign, percakapan kembali tidak bertuan.
  @IsOptional()
  @IsUUID()
  agentId!: string | null;
}

export class ChangeStatusDto {
  @IsString()
  status!: string;
}

export class AddLabelDto {
  @IsString()
  @Matches(/\S/, { message: 'Label wajib diisi.' })
  @MaxLength(50, { message: 'Label maksimal 50 karakter.' })
  label!: string;
}

export class AddNoteDto {
  @IsString()
  @Matches(/\S/, { message: 'Isi catatan wajib diisi.' })
  @MaxLength(2000, { message: 'Isi catatan maksimal 2000 karakter.' })
  body!: string;
}
