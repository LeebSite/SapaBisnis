// DTO booking Tahap 4 v2, meniru BookingsController v1.
export interface BookingDto {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  catalogItemId: string | null;
  catalogItemName: string | null;
  orderId: string | null;
  resource: string;
  startAt: string;
  endAt: string;
  status: string;
  notes: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ListBookingsParams {
  page?: number;
  pageSize?: number;
  contactId?: string;
  resource?: string;
  status?: string;
  // yyyy-MM-dd: slot yang bersinggungan dengan tanggal itu (WIB).
  date?: string;
}
