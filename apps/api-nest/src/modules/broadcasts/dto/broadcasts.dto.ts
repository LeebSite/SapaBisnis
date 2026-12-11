import { Transform } from 'class-transformer';
import {
  IsIn,
  IsInt,
  IsOptional,
  IsString,
  IsUUID,
  MaxLength,
} from 'class-validator';

export class ListBroadcastsQueryDto {
  @IsOptional()
  @Transform(({ value }) => Number(value))
  @IsInt()
  page?: number;

  @IsOptional()
  @Transform(({ value }) => Number(value))
  @IsInt()
  pageSize?: number;

  @IsOptional()
  @IsIn(['Draft', 'Sending', 'Completed', 'Cancelled'])
  status?: string;
}

export class CreateBroadcastDto {
  @IsUUID()
  messageTemplateId!: string;

  // Label kontak target; kosong = semua kontak opt-in.
  @IsOptional()
  @IsString()
  @MaxLength(100)
  targetLabel?: string | null;
}
