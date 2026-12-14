import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-landing-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `<main class="mx-auto flex min-h-screen w-full max-w-md flex-col justify-center px-4 py-8 text-center">
    <h1 class="text-3xl font-bold text-slate-900">Personal Expense Tracker</h1>
    <p class="mt-3 text-slate-700">Record what you spend, organise it by category and see where your money goes.</p>
    <div class="mt-8 flex flex-col gap-3 sm:flex-row sm:justify-center">
      <a routerLink="/login" class="rounded-md bg-indigo-700 px-5 py-2 font-medium text-white hover:bg-indigo-800">Log in</a>
      <a routerLink="/register" class="rounded-md border border-indigo-700 px-5 py-2 font-medium text-indigo-700 hover:bg-indigo-50">Register</a>
    </div>
  </main>`,
})
export class LandingPage {}
