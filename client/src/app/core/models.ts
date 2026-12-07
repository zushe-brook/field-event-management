// Shapes returned by the server (FieldEvents.Application.Events).
export interface EventSummary {
  id: string;
  title: string;
  description: string | null;
  sourceId: string;
  sourceType: string;
  priority: string;
  status: string;
  locationText: string | null;
  occurredAt: string;
  createdAt: string;
}

export interface HistoryItem {
  type: string;
  toStatus: string;
  changedByUserId: string | null;
  changedAt: string;
  note: string | null;
}

export interface EventDetails {
  event: EventSummary;
  history: HistoryItem[];
}

export interface LoginResponse {
  accessToken: string;
  expiresAt: string;
  role: 'Dispatcher' | 'Technician';
}
