import { TestBed } from '@angular/core/testing';
import { MAX_LOAD_KG, WeightStepper } from './weight-stepper';

describe('WeightStepper', () => {
  function create(value: number, step = 2.5) {
    const fixture = TestBed.createComponent(WeightStepper);
    fixture.componentRef.setInput('value', value);
    fixture.componentRef.setInput('step', step);
    fixture.detectChanges();
    const emitted: number[] = [];
    fixture.componentInstance.valueChange.subscribe((next) => emitted.push(next));
    const plus = fixture.nativeElement.querySelectorAll('button')[1] as HTMLButtonElement;
    return { fixture, emitted, plus };
  }

  // Report G11: the server takes at most 1000 kg, so the screen must not build a set it would refuse.
  it('stops at the largest load the server accepts', () => {
    const { fixture, emitted, plus } = create(MAX_LOAD_KG);

    expect(plus.disabled).toBe(true);
    fixture.componentInstance.increase();
    expect(emitted).toEqual([]);
  });

  it('still steps up to the limit itself', () => {
    const { fixture, emitted, plus } = create(MAX_LOAD_KG - 2.5);

    expect(plus.disabled).toBe(false);
    fixture.componentInstance.increase();
    expect(emitted).toEqual([MAX_LOAD_KG]);
  });
});
