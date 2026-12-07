import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { Observable } from 'rxjs';
import { AuthService } from './auth.service';
import { EventDetails, EventSummary } from './models';

@Injectable({ providedIn: 'root' })
export class EventsService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly list = signal<EventSummary[]>([]);
  private hub?: HubConnection;

  readonly events = this.list.asReadonly();

  load(): void {
    this.http.get<EventSummary[]>('/api/events').subscribe(events => this.list.set(events));
  }

  handleEventCreated(e: EventSummary): void {
    this.list.update(events => (events.some(x => x.id === e.id) ? events : [e, ...events]));
  }

  details(id: string): Observable<EventDetails> {
    return this.http.get<EventDetails>(`/api/events/${id}`);
  }

  /** Opens the real-time connection. After a reconnect the list is reloaded, to catch events missed while offline. */
  async connect(): Promise<void> {
    this.hub = new HubConnectionBuilder()
      .withUrl('/hubs/events', { accessTokenFactory: () => this.auth.token() ?? '' })
      .withAutomaticReconnect()
      .build();
    this.hub.on('EventCreated', (e: EventSummary) => this.handleEventCreated(e));
    this.hub.onreconnected(() => this.load());
    await this.hub.start();
  }

  disconnect(): Promise<void> {
    return this.hub?.stop() ?? Promise.resolve();
  }
}
