import { Component, computed, input } from '@angular/core';

/**
 * An email address that, when it does not fit on one line, breaks before the @ and not inside the domain.
 * The text stays the address, with no spaces added, so that it can be copied.
 */
@Component({
  selector: 'app-email-address',
  // Inline on purpose: the line break a separate file ends with would become a space after the address.
  template: '{{ name() }}<wbr />{{ domain() }}',
  // Only for a name too long for the line by itself.
  styles: ':host { overflow-wrap: anywhere; }',
})
export class EmailAddress {
  readonly email = input.required<string>();

  protected readonly name = computed(() => this.email().slice(0, this.at()));
  protected readonly domain = computed(() => this.email().slice(this.at()));

  private readonly at = computed(() => {
    const index = this.email().lastIndexOf('@');
    return index < 0 ? this.email().length : index;
  });
}
