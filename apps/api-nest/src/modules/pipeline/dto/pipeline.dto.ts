import {
  ArrayNotEmpty,
  IsArray,
  IsInt,
  IsNumber,
  IsOptional,
  IsString,
  IsUUID,
  Matches,
  MaxLength,
  Min,
} from 'class-validator';

// DTO request pipeline, batasnya meniru validator v1: nama tahap 50,
// judul kartu 200, catatan 2000, nilai tidak boleh negatif.
export class CreateStageDto {
  @IsString()
  @Matches(/\S/, { message: 'Nama tahap wajib diisi.' })
  @MaxLength(50, { message: 'Nama tahap maksimal 50 karakter.' })
  name!: string;

  // null = tahap baru ditaruh paling akhir.
  @IsOptional()
  @IsInt()
  @Min(0)
  sortOrder?: number | null;
}

export class UpdateStageDto {
  @IsString()
  @Matches(/\S/, { message: 'Nama tahap wajib diisi.' })
  @MaxLength(50, { message: 'Nama tahap maksimal 50 karakter.' })
  name!: string;
}

export class ReorderStagesDto {
  @IsArray()
  @ArrayNotEmpty()
  @IsUUID('all', { each: true })
  stageIds!: string[];
}

export class CreateDealDto {
  @IsUUID()
  contactId!: string;

  @IsUUID()
  pipelineStageId!: string;

  @IsString()
  @Matches(/\S/, { message: 'Judul kartu wajib diisi.' })
  @MaxLength(200, { message: 'Judul kartu maksimal 200 karakter.' })
  title!: string;

  @IsOptional()
  @IsNumber()
  @Min(0, { message: 'Nilai deal tidak boleh negatif.' })
  value?: number;

  @IsOptional()
  @IsString()
  @MaxLength(2000, { message: 'Catatan maksimal 2000 karakter.' })
  notes?: string | null;
}

export class UpdateDealDto {
  @IsOptional()
  @IsString()
  @Matches(/\S/, { message: 'Judul kartu wajib diisi.' })
  @MaxLength(200, { message: 'Judul kartu maksimal 200 karakter.' })
  title?: string;

  @IsOptional()
  @IsNumber()
  @Min(0, { message: 'Nilai deal tidak boleh negatif.' })
  value?: number;

  @IsOptional()
  @IsString()
  @MaxLength(2000, { message: 'Catatan maksimal 2000 karakter.' })
  notes?: string | null;
}

export class MoveDealDto {
  @IsUUID()
  toPipelineStageId!: string;

  // null = kartu ditaruh paling bawah di tahap tujuan.
  @IsOptional()
  @IsInt()
  @Min(0)
  position?: number | null;
}
