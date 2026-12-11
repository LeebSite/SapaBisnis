// DTO katalog Tahap 4 v2, meniru CatalogController v1.
export interface CatalogItemDto {
  id: string;
  name: string;
  description: string | null;
  category: string | null;
  price: number;
  isAvailable: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface ListCatalogParams {
  page?: number;
  pageSize?: number;
  search?: string;
  category?: string;
  availableOnly?: boolean;
}
