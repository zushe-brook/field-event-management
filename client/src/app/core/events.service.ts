import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { EventDetails, EventSummary } from './models';

@Injectable({ providedIn: 'root' })
export class EventsService {
  events(): EventSummary[] { throw new Error('Not implemented'); }
  load(): void { throw new Error('Not implemented'); }
  handleEventCreated(_e: EventSummary): void { throw new Error('Not implemented'); }
  details(_id: string): Observable<EventDetails> { throw new Error('Not implemented'); }
}
