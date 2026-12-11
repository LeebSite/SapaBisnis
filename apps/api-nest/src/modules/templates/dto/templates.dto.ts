import { Transform } from 'class-transformer';
import {
  IsBoolean,
  IsIn,
  IsInt,
  IsOptional,
  IsString,
  Matches,
  MaxLength,
} from 'class-validator';

export class ListTemplatesQueryDto {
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
  @IsIn(['marketing', 'utility'])
  category?: string;

  @IsOptional()
  @Transform(({ value }) => value === 'true' || value === true)
  @IsBoolean()
  activeOnly?: boolean;
}

export class CreateTemplateDto {
  @IsString()
  @Matches(/\S/, { message: 'Nama template wajib diisi.' })
  @MaxLength(100, { message: 'Nama template maksimal 100 karakter.' })
  name!: string;

  @IsOptional()
  @IsIn(['marketing', 'utility'], {
    message: 'Kategori harus marketing atau utility.',
  })
  category?: string;

  @IsString()
  @Matches(/\S/, { message: 'Isi template wajib diisi.' })
  @MaxLength(4000, { message: 'Isi template maksimal 4000 karakter.' })
  body!: string;

  @IsOptional()
  @IsString()
  @MaxLength(10)
  language?: string;

  @IsOptional()
  @IsString()
  @MaxLength(100)
  metaTemplateName?: string | null;

  @IsOptional()
  @IsBoolean()
  isActive?: boolean;
}

export class UpdateTemplateDto extends CreateTemplateDto {}
