import { Transform } from 'class-transformer';
import {
  IsArray,
  IsBoolean,
  IsInt,
  IsOptional,
  IsString,
  Matches,
  MaxLength,
} from 'class-validator';

// DTO request kontak, batasnya meniru validator v1: label maksimal
// 50 karakter dan wajib berisi selain spasi.
export class ListContactsQueryDto {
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

  @IsOptional()
  @IsString()
  label?: string;

  @IsOptional()
  @Transform(({ value }) => value === 'true' || value === true)
  @IsBoolean()
  optInBroadcast?: boolean;
}

export class CreateContactDto {
  @IsString()
  @Matches(/\S/, { message: 'Nomor WhatsApp wajib diisi.' })
  @MaxLength(30, { message: 'Nomor WhatsApp maksimal 30 karakter.' })
  phoneNumber!: string;

  @IsOptional()
  @IsString()
  @MaxLength(200, { message: 'Nama maksimal 200 karakter.' })
  name?: string | null;

  @IsOptional()
  @IsString()
  @MaxLength(50)
  source?: string;

  @IsOptional()
  @IsBoolean()
  optInBroadcast?: boolean;

  @IsOptional()
  @IsArray()
  @IsString({ each: true })
  @MaxLength(50, { each: true, message: 'Label maksimal 50 karakter.' })
  labels?: string[];
}

export class UpdateContactDto {
  @IsOptional()
  @IsString()
  @MaxLength(200, { message: 'Nama maksimal 200 karakter.' })
  name?: string | null;

  @IsOptional()
  @IsString()
  @MaxLength(50)
  source?: string;

  @IsOptional()
  @IsBoolean()
  optInBroadcast?: boolean;

  // null = label tidak diubah, selain itu replace-all, sama seperti v1.
  @IsOptional()
  @IsArray()
  @IsString({ each: true })
  @MaxLength(50, { each: true, message: 'Label maksimal 50 karakter.' })
  labels?: string[] | null;
}
