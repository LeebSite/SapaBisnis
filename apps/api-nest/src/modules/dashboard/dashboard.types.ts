// DTO dashboard Tahap 7 v2, bentuknya sama dengan DashboardSummaryDto v1.
export interface RecentConversationDto {
  conversationId: string;
  contactName: string;
  contactPhone: string;
  status: string;
  lastMessage: string | null;
  lastMessageAt: string | null;
}

export interface RecentOrderDto {
  orderId: string;
  contactName: string;
  total: number;
  status: string;
  createdAt: string;
}

export interface DashboardSummaryDto {
  messagesToday: number;
  openConversations: number;
  ordersToday: number;
  revenueToday: number;
  bookingsToday: number;
  recentConversations: RecentConversationDto[];
  recentOrders: RecentOrderDto[];
}
