import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Tonnage } from './tonnage';
import { Volume } from './volume';

/** Izveštaj o testiranju, G8: „7,628 kg“ se kod nas čita kao sedam i po kilograma. */
describe('brojevi u statistici', () => {
  const show = (component: Type<unknown>, url: string, answer: unknown) => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(component);
    fixture.componentRef.setInput('mesocycles', [{ id: 'm1', name: 'Blok 1', durationWeeks: 4 }]);
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne((request) => request.url.endsWith(url)).flush(answer as object);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  };

  it('tonaža nedelje i zbir bloka imaju tačku za hiljade', () => {
    const text = show(Tonnage, '/analytics/tonnage', [
      { weekNumber: 1, isDeload: false, tonnageKg: 7627.6 },
      { weekNumber: 2, isDeload: false, tonnageKg: 5000 },
    ]);

    expect(text).toContain('7.628 kg');
    expect(text).toContain('Ukupno: 12.628 kg');
  });

  it('serije i cilj nedelje imaju zarez, a imenica pravi oblik', () => {
    const item = { mev: 8, mav: 14, mrv: 20, defaultMev: 8, defaultMav: 14, defaultMrv: 20, isPersonal: true };
    const text = show(Volume, '/analytics/volume', [
      { ...item, muscle: 'Upper Back', sets: 3, weekTargetSets: null, isDeloadWeek: false, status: 'below' },
      { ...item, muscle: 'Chest', sets: 12.5, weekTargetSets: 16.8, isDeloadWeek: false, status: 'optimal' },
    ]);

    expect(text).toContain('12,5 serija');
    expect(text).toContain('cilj ove nedelje 16,8');
    expect(text).toContain('3 serije');
    // Glave leđa dolaze iza grudi, bez obzira na redosled sa servera.
    expect(text).toMatch(/Grudi.*Gornja leđa/);
    expect(text).toContain('Granice za 2 mišićne grupe su prilagođene');
  });
});
