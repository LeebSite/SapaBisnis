// DTO order Tahap 4 v2, meniru OrdersController v1.
export interface OrderItemDto {
  id: string;
  catalogItemId: string | null;
  name: string;
  price: number;
  quantity: number;
  subtotal: number;
}

export interface OrderDto {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  conversationId: string | null;
  dealId: string | null;
  status: string;
  total: number;
  notes: string | null;
  items: OrderItemDto[];
  createdAt: string;
  updatedAt: string;
}

export interface ListOrdersParams {
  page?: number;
  pageSize?: number;
  contactId?: string;
  status?: string;
}
