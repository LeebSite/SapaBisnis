// DTO FAQ toko Tahap 6 v2, bentuknya sama dengan v1.
export interface FaqDto {
  id: string;
  question: string;
  answer: string;
  keywords: string | null;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface ListFaqsParams {
  page?: number;
  pageSize?: number;
  search?: string;
  activeOnly?: boolean;
}
