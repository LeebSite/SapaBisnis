// DTO pipeline Tahap 3 v2, meniru PipelineController v1.
export interface PipelineStageDto {
  id: string;
  name: string;
  sortOrder: number;
  dealCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface DealDto {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  pipelineStageId: string;
  stageName: string;
  title: string;
  value: number;
  notes: string | null;
  position: number;
  createdAt: string;
  updatedAt: string;
}

export interface DealHistoryDto {
  id: string;
  fromPipelineStageId: string | null;
  fromStageName: string | null;
  toPipelineStageId: string;
  toStageName: string;
  movedByUserId: string | null;
  movedByName: string | null;
  createdAt: string;
}

export interface DealDetailDto extends DealDto {
  history: DealHistoryDto[];
}

export interface BoardColumnDto {
  stage: PipelineStageDto;
  deals: DealDto[];
}

export interface BoardDto {
  columns: BoardColumnDto[];
}
