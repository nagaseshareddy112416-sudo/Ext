import { Injectable, computed, signal } from '@angular/core';

export type ThemePreference = 'dark' | 'light' | 'system';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly mediaQuery = typeof window !== 'undefined'
    ? window.matchMedia('(prefers-color-scheme: dark)')
    : null;

  readonly preference = signal<ThemePreference>(this.loadStoredPreference());
  readonly systemIsDark = signal<boolean>(this.mediaQuery ? this.mediaQuery.matches : true);

  /** Resolved effective theme ('dark' | 'light'). */
  readonly theme = computed<'dark' | 'light'>(() => {
    const pref = this.preference();
    if (pref === 'system') {
      return this.systemIsDark() ? 'dark' : 'light';
    }
    return pref;
  });

  constructor() {
    if (this.mediaQuery) {
      this.mediaQuery.addEventListener('change', (e) => {
        this.systemIsDark.set(e.matches);
        this.apply(this.theme());
      });
    }
    this.apply(this.theme());
  }

  setPreference(pref: ThemePreference) {
    this.preference.set(pref);
    localStorage.setItem('reproduce_theme', pref);
    this.apply(this.theme());
  }

  toggle() {
    const next: ThemePreference = this.theme() === 'dark' ? 'light' : 'dark';
    this.setPreference(next);
  }

  private loadStoredPreference(): ThemePreference {
    const stored = localStorage.getItem('reproduce_theme');
    if (stored === 'dark' || stored === 'light' || stored === 'system') return stored;
    return 'dark';
  }

  private apply(mode: 'dark' | 'light') {
    if (typeof document !== 'undefined') {
      document.documentElement.setAttribute('data-theme', mode);
    }
  }
}
