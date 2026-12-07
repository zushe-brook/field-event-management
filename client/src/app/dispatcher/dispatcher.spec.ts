import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of } from 'rxjs';
import { EventsService } from '../core/events.service';
import { EventSummary } from '../core/models';
import { Dispatcher } from './dispatcher';

const event: EventSummary = {
  id: 'a', title: 'Pump pressure low', description: null, sourceId: 'sensor-12', sourceType: 'Sensor',
  priority: 'High', status: 'New', locationText: 'Station 4', occurredAt: '2026-12-07T10:00:00Z', createdAt: '2026-12-07T10:00:01Z',
};

describe('Dispatcher', () => {
  const events = signal<EventSummary[]>([event]);
  const service = {
    events,
    load: vi.fn(),
    connect: vi.fn(() => Promise.resolve()),
    disconnect: vi.fn(() => Promise.resolve()),
    details: vi.fn(() => of({
      event,
      history: [{ type: 'Received', toStatus: 'New', changedByUserId: null, changedAt: '2026-12-07T10:00:01Z', note: null }],
    })),
  };

  async function render() {
    TestBed.configureTestingModule({ imports: [Dispatcher], providers: [{ provide: EventsService, useValue: service }] });
    const fixture = TestBed.createComponent(Dispatcher);
    await fixture.whenStable();
    return fixture;
  }

  it('connects for real-time updates and loads the list', async () => {
    const fixture = await render();

    expect(service.connect).toHaveBeenCalled();
    expect(service.load).toHaveBeenCalled();
    expect(fixture.nativeElement.textContent).toContain('Pump pressure low');
  });

  it('shows the status history of the clicked event', async () => {
    const fixture = await render();

    (fixture.nativeElement.querySelector('[data-event-id="a"]') as HTMLElement).click();
    await fixture.whenStable();

    expect(service.details).toHaveBeenCalledWith('a');
    expect(fixture.nativeElement.querySelector('[data-history]')?.textContent).toContain('Received');
  });
});
