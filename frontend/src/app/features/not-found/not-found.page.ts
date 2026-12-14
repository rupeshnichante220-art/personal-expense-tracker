import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `<main class="mx-auto flex min-h-screen w-full max-w-md flex-col justify-center px-4 text-center">
    <h1 class="text-2xl font-semibold text-slate-900">Page not found</h1>
    <p class="mt-2 text-slate-700">The page you are looking for does not exist.</p>
    <a routerLink="/" class="mt-6 font-medium text-indigo-700 underline">Go to the home page</a>
  </main>`,
})
export class NotFoundPage {}
