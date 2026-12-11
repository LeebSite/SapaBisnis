// DTO kontak Tahap 3 v2, bentuknya meniru ContactsController v1.
// Nilai uang dikirim sebagai number (rupiah), tanggal ISO string.

export interface ContactListDto {
  id: string;
  phoneNumber: string;
  name: string | null;
  source: string;
  optInBroadcast: boolean;
  lastSeenAt: string | null;
  labels: string[];
  conversationCount: number;
  dealCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface ContactMessageDto {
  id: string;
  conversationId: string;
  direction: string;
  sender: string;
  type: string;
  body: string;
  sentAt: string;
}

export interface ContactConversationDto {
  id: string;
  status: string;
  assignedAgentId: string | null;
  lastMessageAt: string | null;
  messages: ContactMessageDto[];
}

export interface ContactDealDto {
  id: string;
  pipelineStageId: string;
  stageName: string;
  title: string;
  value: number;
  notes: string | null;
  position: number;
  createdAt: string;
  updatedAt: string;
}

export interface ContactDetailDto extends ContactListDto {
  conversations: ContactConversationDto[];
  deals: ContactDealDto[];
}

export interface ListContactsParams {
  page?: number;
  pageSize?: number;
  search?: string;
  label?: string;
  optInBroadcast?: boolean;
}

export interface CreateContactInput {
  phoneNumber: string;
  name?: string | null;
  source?: string;
  optInBroadcast?: boolean;
  labels?: string[];
}

export interface UpdateContactInput {
  name?: string | null;
  source?: string;
  optInBroadcast?: boolean;
  // null/undefined = label tidak diubah, selain itu replace-all (v1).
  labels?: string[] | null;
}
