import { Transform } from 'class-transformer';
import {
  IsBoolean,
  IsInt,
  IsNumber,
  IsOptional,
  IsString,
  Matches,
  MaxLength,
  Min,
} from 'class-validator';

export class ListCatalogQueryDto {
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
  category?: string;

  @IsOptional()
  @Transform(({ value }) => value === 'true' || value === true)
  @IsBoolean()
  availableOnly?: boolean;
}

export class CreateCatalogItemDto {
  @IsString()
  @Matches(/\S/, { message: 'Nama item wajib diisi.' })
  @MaxLength(200, { message: 'Nama item maksimal 200 karakter.' })
  name!: string;

  @IsOptional()
  @IsString()
  @MaxLength(2000)
  description?: string | null;

  @IsOptional()
  @IsString()
  @MaxLength(100)
  category?: string | null;

  @IsOptional()
  @IsNumber()
  @Min(0, { message: 'Harga tidak boleh negatif.' })
  price?: number;

  @IsOptional()
  @IsBoolean()
  isAvailable?: boolean;
}

export class UpdateCatalogItemDto {
  @IsOptional()
  @IsString()
  @Matches(/\S/, { message: 'Nama item wajib diisi.' })
  @MaxLength(200, { message: 'Nama item maksimal 200 karakter.' })
  name?: string;

  @IsOptional()
  @IsString()
  @MaxLength(2000)
  description?: string | null;

  @IsOptional()
  @IsString()
  @MaxLength(100)
  category?: string | null;

  @IsOptional()
  @IsNumber()
  @Min(0, { message: 'Harga tidak boleh negatif.' })
  price?: number;

  @IsOptional()
  @IsBoolean()
  isAvailable?: boolean;
}
