import { Injectable, Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';

// Client Midtrans Core API QRIS Tahap 5 v2, meniru MidtransClient v1:
// POST /v2/charge payment_type "qris", Basic auth Server Key, URL QR
// dari action generate-qr-code. Sandbox api.sandbox.midtrans.com,
// produksi api.midtrans.com.

export const MIDTRANS_CLIENT = 'MIDTRANS_CLIENT';

export interface QrisChargeResult {
  transactionId: string | null;
  status: string;
  qrCodeUrl: string | null;
}

export interface IMidtransClient {
  chargeQris(params: {
    midtransOrderId: string;
    grossAmount: number;
    customerName?: string | null;
    customerPhone?: string;
  }): Promise<QrisChargeResult>;
}

export class MidtransError extends Error {
  constructor(
    message: string,
    readonly statusCode: number,
  ) {
    super(message);
    this.name = 'MidtransError';
  }
}

@Injectable()
export class MidtransClient implements IMidtransClient {
  private readonly logger = new Logger(MidtransClient.name);

  constructor(private readonly config: ConfigService) {}

  async chargeQris(params: {
    midtransOrderId: string;
    grossAmount: number;
    customerName?: string | null;
    customerPhone?: string;
  }): Promise<QrisChargeResult> {
    const serverKey = this.config.get<string>('midtrans.serverKey') ?? '';
    if (!serverKey || serverKey === 'CHANGE_ME') {
      throw new MidtransError(
        'MIDTRANS_SERVER_KEY belum dikonfigurasi.',
        502,
      );
    }
    const isProduction =
      this.config.get<boolean>('midtrans.isProduction') ?? false;
    const baseUrl = isProduction
      ? 'https://api.midtrans.com'
      : 'https://api.sandbox.midtrans.com';
    const auth = Buffer.from(`${serverKey}:`).toString('base64');
    let response: Response;
    try {
      response = await fetch(`${baseUrl}/v2/charge`, {
        method: 'POST',
        headers: {
          Authorization: `Basic ${auth}`,
          'Content-Type': 'application/json',
          Accept: 'application/json',
        },
        body: JSON.stringify({
          payment_type: 'qris',
          transaction_details: {
            order_id: params.midtransOrderId,
            gross_amount: Math.round(params.grossAmount),
          },
          customer_details: {
            first_name: params.customerName ?? 'Pelanggan',
            phone: params.customerPhone,
          },
          qris: { acquirer: 'gopay' },
        }),
      });
    } catch (error) {
      this.logger.error(`Midtrans tidak terjangkau: ${String(error)}`);
      throw new MidtransError('Midtrans tidak terjangkau.', 502);
    }
    const body = (await response.json().catch(() => ({}))) as {
      transaction_id?: string;
      transaction_status?: string;
      status_message?: string;
      actions?: { name: string; url: string }[];
    };
    if (!response.ok) {
      throw new MidtransError(
        body.status_message ?? `Midtrans menolak charge (${response.status}).`,
        502,
      );
    }
    const qrAction = body.actions?.find(
      (action) => action.name === 'generate-qr-code',
    );
    return {
      transactionId: body.transaction_id ?? null,
      status: body.transaction_status ?? 'pending',
      qrCodeUrl: qrAction?.url ?? null,
    };
  }
}
