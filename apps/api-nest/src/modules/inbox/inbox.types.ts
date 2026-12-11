// DTO inbox Tahap 2 v2, bentuknya sama dengan InboxDtos v1 (.NET).
// Status, arah, dan pengirim dikirim sebagai string
// ("Open"/"Pending"/"Resolved", "In"/"Out", "Customer"/"Agent"/"Ai")
// supaya mudah dibaca client web tanpa tabel enum. Nama field camelCase
// mengikuti JSON bawaan ASP.NET di v1.

export interface MessageDto {
  id: string;
  direction: string;
  sender: string;
  type: string;
  body: string;
  provider: string;
  sentByUserId: string | null;
  isRead: boolean;
  sentAt: string;
  createdAt: string;
}

export interface ConversationLabelDto {
  id: string;
  label: string;
  createdAt: string;
  createdBy: string | null;
}

export interface ConversationNoteDto {
  id: string;
  body: string;
  createdByUserId: string | null;
  createdBy: string | null;
  createdAt: string;
}

export interface ConversationListDto {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  status: string;
  aiEnabled: boolean;
  assignedAgentId: string | null;
  assignedAgentName: string | null;
  lastMessageAt: string | null;
  lastMessageBody: string | null;
  unreadCount: number;
  labels: string[];
  createdAt: string;
}

export interface ConversationDetailDto {
  id: string;
  contactId: string;
  contactName: string | null;
  phoneNumber: string;
  status: string;
  aiEnabled: boolean;
  assignedAgentId: string | null;
  assignedAgentName: string | null;
  lastMessageAt: string | null;
  createdAt: string;
  labels: string[];
  notes: ConversationNoteDto[];
  messages: MessageDto[];
}

// Hasil balasan: pesan yang tersimpan + apakah percakapan dibuka
// kembali dari Resolved (untuk event ConversationStatusChanged).
export interface ReplyResult {
  message: MessageDto;
  wasReopened: boolean;
}

// Bentuk paginasi sama dengan PagedResult v1.
export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface ListConversationsParams {
  page?: number;
  pageSize?: number;
  search?: string;
  status?: string;
}
