import { DatePipe } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { EventsService } from '../core/events.service';
import { EventDetails } from '../core/models';

@Component({
  selector: 'app-dispatcher',
  imports: [DatePipe],
  template: `
    <h1>Active events</h1>
    <table>
      <thead><tr><th>Received</th><th>Title</th><th>Source</th><th>Priority</th><th>Status</th><th>Location</th></tr></thead>
      <tbody>
        @for (e of events(); track e.id) {
          <tr [attr.data-event-id]="e.id" (click)="select(e.id)" [class.selected]="selected()?.event?.id === e.id">
            <td>{{ e.createdAt | date: 'HH:mm:ss' }}</td>
            <td>{{ e.title }}</td>
            <td>{{ e.sourceId }}</td>
            <td>{{ e.priority }}</td>
            <td>{{ e.status }}</td>
            <td>{{ e.locationText }}</td>
          </tr>
        } @empty {
          <tr><td colspan="6">No active events.</td></tr>
        }
      </tbody>
    </table>

    @if (selected(); as d) {
      <section data-history>
        <h2>{{ d.event.title }}: history</h2>
        <ol>
          @for (h of d.history; track $index) {
            <li>{{ h.changedAt | date: 'HH:mm:ss' }} {{ h.type }} → {{ h.toStatus }} {{ h.note }}</li>
          }
        </ol>
      </section>
    }
  `,
  styles: `
    table { border-collapse: collapse; width: 100%; }
    th, td { border-bottom: 1px solid #ddd; padding: 6px; text-align: left; }
    tbody tr { cursor: pointer; }
    tr.selected { background: #eef; }
  `,
})
export class Dispatcher implements OnInit, OnDestroy {
  private readonly service = inject(EventsService);
  protected readonly events = this.service.events;
  protected readonly selected = signal<EventDetails | null>(null);

  async ngOnInit(): Promise<void> {
    // Connect first, then load, so no event created in between is missed; the list ignores duplicates.
    await this.service.connect();
    this.service.load();
  }

  ngOnDestroy(): void {
    void this.service.disconnect();
  }

  select(id: string): void {
    this.service.details(id).subscribe(d => this.selected.set(d));
  }
}
