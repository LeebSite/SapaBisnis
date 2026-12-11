// DTO broadcast Tahap 6 v2, bentuknya sama dengan v1.
export interface BroadcastRecipientDto {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  renderedBody: string;
  status: string;
  errorMessage: string | null;
  sentAt: string | null;
}

export interface BroadcastDto {
  id: string;
  messageTemplateId: string;
  templateName: string | null;
  status: string;
  targetLabel: string | null;
  totalRecipients: number;
  sentCount: number;
  failedCount: number;
  sentAt: string | null;
  createdAt: string;
  updatedAt: string;
  recipients?: BroadcastRecipientDto[];
}

export interface ListBroadcastsParams {
  page?: number;
  pageSize?: number;
  status?: string;
}
