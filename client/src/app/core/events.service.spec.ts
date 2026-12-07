import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { EventsService } from './events.service';
import { EventSummary } from './models';

const event = (id: string, title = 'Pump pressure low'): EventSummary => ({
  id, title, description: null, sourceId: 'sensor-12', sourceType: 'Sensor', priority: 'Normal',
  status: 'New', locationText: 'Station 4', occurredAt: '2026-12-07T10:00:00Z', createdAt: '2026-12-07T10:00:01Z',
});

describe('EventsService', () => {
  let http: HttpTestingController;
  let service: EventsService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(EventsService);
  });

  afterEach(() => http.verify());

  it('loads the active events', () => {
    service.load();
    http.expectOne('/api/events').flush([event('a'), event('b')]);

    expect(service.events().map(e => e.id)).toEqual(['a', 'b']);
  });

  it('puts a new real-time event at the top of the list', () => {
    service.load();
    http.expectOne('/api/events').flush([event('a')]);

    service.handleEventCreated(event('b'));

    expect(service.events().map(e => e.id)).toEqual(['b', 'a']);
  });

  it('ignores a real-time event that is already in the list', () => {
    service.load();
    http.expectOne('/api/events').flush([event('a')]);

    service.handleEventCreated(event('a'));

    expect(service.events().length).toBe(1);
  });

  it('gets an event with its status history', () => {
    let history: string[] = [];
    service.details('a').subscribe(d => (history = d.history.map(h => h.toStatus)));

    http.expectOne('/api/events/a').flush({
      event: event('a'),
      history: [{ type: 'Received', toStatus: 'New', changedByUserId: null, changedAt: '2026-12-07T10:00:01Z', note: null }],
    });

    expect(history).toEqual(['New']);
  });
});
