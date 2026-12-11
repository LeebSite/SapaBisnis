// DTO pembayaran Tahap 5 v2, meniru PaymentDto v1.
export interface PaymentDto {
  id: string;
  orderId: string;
  midtransOrderId: string;
  transactionId: string | null;
  status: string;
  grossAmount: number;
  paymentType: string;
  qrCodeUrl: string | null;
  createdAt: string;
  updatedAt: string;
}

// Notifikasi webhook Midtrans, field yang dipakai handler v1.
export interface MidtransNotification {
  order_id?: string;
  transaction_id?: string;
  transaction_status?: string;
  status_code?: string;
  gross_amount?: string;
  signature_key?: string;
  payment_type?: string;
  [key: string]: unknown;
}

export interface WebhookResult {
  payment: PaymentDto | null;
  orderPaid: boolean;
  error?: string;
}
