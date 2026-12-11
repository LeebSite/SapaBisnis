import { Transform } from 'class-transformer';
import {
  IsInt,
  IsISO8601,
  IsOptional,
  IsString,
  IsUUID,
  Matches,
  MaxLength,
} from 'class-validator';

export class ListBookingsQueryDto {
  @IsOptional()
  @Transform(({ value }) => Number(value))
  @IsInt()
  page?: number;

  @IsOptional()
  @Transform(({ value }) => Number(value))
  @IsInt()
  pageSize?: number;

  @IsOptional()
  @IsUUID()
  contactId?: string;

  @IsOptional()
  @IsString()
  resource?: string;

  @IsOptional()
  @IsString()
  status?: string;

  @IsOptional()
  @IsString()
  @Matches(/^\d{4}-\d{2}-\d{2}$/, {
    message: 'Tanggal harus berformat yyyy-MM-dd.',
  })
  date?: string;
}

export class CreateBookingDto {
  @IsUUID()
  contactId!: string;

  @IsOptional()
  @IsUUID()
  catalogItemId?: string | null;

  @IsOptional()
  @IsUUID()
  orderId?: string | null;

  @IsString()
  @Matches(/\S/, { message: 'Resource wajib diisi.' })
  @MaxLength(200, { message: 'Resource maksimal 200 karakter.' })
  resource!: string;

  @IsISO8601()
  startAt!: string;

  @IsISO8601()
  endAt!: string;

  @IsOptional()
  @IsString()
  @MaxLength(2000)
  notes?: string | null;
}
