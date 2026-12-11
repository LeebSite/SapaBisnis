import { Transform } from 'class-transformer';
import {
  IsBoolean,
  IsInt,
  IsOptional,
  IsString,
  Matches,
  MaxLength,
} from 'class-validator';

export class ListFaqsQueryDto {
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
  @Transform(({ value }) => value === 'true' || value === true)
  @IsBoolean()
  activeOnly?: boolean;
}

export class CreateFaqDto {
  @IsString()
  @Matches(/\S/, { message: 'Pertanyaan FAQ wajib diisi.' })
  @MaxLength(500, { message: 'Pertanyaan maksimal 500 karakter.' })
  question!: string;

  @IsString()
  @Matches(/\S/, { message: 'Jawaban FAQ wajib diisi.' })
  @MaxLength(4000, { message: 'Jawaban maksimal 4000 karakter.' })
  answer!: string;

  @IsOptional()
  @IsString()
  @MaxLength(500)
  keywords?: string | null;

  @IsOptional()
  @IsBoolean()
  isActive?: boolean;
}

export class UpdateFaqDto extends CreateFaqDto {}
