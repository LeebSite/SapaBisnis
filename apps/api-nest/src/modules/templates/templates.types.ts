// DTO template pesan Tahap 6 v2, bentuknya sama dengan v1.
export interface MessageTemplateDto {
  id: string;
  name: string;
  category: string;
  body: string;
  language: string;
  metaTemplateName: string | null;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface ListTemplatesParams {
  page?: number;
  pageSize?: number;
  search?: string;
  category?: string;
  activeOnly?: boolean;
}
