import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

@Component({
  selector: 'app-error-notice',
  standalone: true,
  imports: [MatIconModule],
  templateUrl: './error-notice.component.html',
  styleUrl: './error-notice.component.scss'
})
export class ErrorNoticeComponent {
  readonly message = input<string | null>(null);

  readonly icon = computed(() => {
    const message = this.message() ?? '';
    if (message.startsWith('Database')) return 'storage';
    if (message.startsWith('API')) return 'cloud_off';
    return 'error_outline';
  });

  readonly lead = computed(() => splitMessage(this.message()).lead);
  readonly rest = computed(() => splitMessage(this.message()).rest);
}

function splitMessage(message: string | null): { lead: string; rest: string } {
  const value = message?.trim() ?? '';
  const splitAt = value.indexOf('. ');
  if (splitAt < 0 || splitAt > 72) return { lead: value, rest: '' };
  return { lead: value.slice(0, splitAt + 1), rest: value.slice(splitAt + 2) };
}
