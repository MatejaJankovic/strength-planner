import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { guestGuard } from './core/auth/guest.guard';
import { SESSION_ROUTE_PATH } from './core/routing/session-route-reuse';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Prijava',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    title: 'Registracija',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register-wizard').then((m) => m.RegisterWizard),
  },
  // Bez guard-a: politika privatnosti mora da se otvori i pre registracije i posle prijave.
  {
    path: 'privacy',
    title: 'Politika privatnosti',
    loadComponent: () => import('./features/privacy/privacy-page').then((m) => m.PrivacyPage),
  },
  // Zaboravljena lozinka i linkovi iz poruka: bez guard-a, jer ih otvara i neko ko je na drugom
  // uređaju ostao prijavljen.
  {
    path: 'forgot-password',
    title: 'Zaboravljena lozinka',
    loadComponent: () => import('./features/auth/forgot-password').then((m) => m.ForgotPassword),
  },
  {
    path: 'reset-password',
    title: 'Nova lozinka',
    loadComponent: () => import('./features/auth/reset-password').then((m) => m.ResetPassword),
  },
  {
    path: 'confirm-email',
    title: 'Potvrda adrese',
    loadComponent: () => import('./features/auth/confirm-email').then((m) => m.ConfirmEmail),
  },
  {
    path: 'confirm-email-change',
    title: 'Potvrda nove adrese',
    loadComponent: () =>
      import('./features/auth/confirm-email-change').then((m) => m.ConfirmEmailChange),
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'workout',
  },
  {
    path: 'workout',
    title: 'Trening',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/workout/workout-dashboard').then((m) => m.WorkoutDashboard),
  },
  {
    path: 'plan',
    title: 'Plan',
    canActivate: [authGuard],
    loadComponent: () => import('./features/macrocycle/plan-home').then((m) => m.PlanHome),
  },
  {
    path: 'analytics',
    title: 'Statistika',
    canActivate: [authGuard],
    loadComponent: () => import('./features/analytics/analytics-home').then((m) => m.AnalyticsHome),
  },
  // Konkretnija putanja ide prva. Sa obrnutim redom radi samo zato što je 'profile'
  // terminalna ruta: poklapanje po prefiksu uspe na segmentu 'profile', ne uspe da potroši
  // 'edit', i router pređe na naredni zapis. Onog dana kada 'profile' dobije `children`,
  // poklapanje uspeva na roditelju i pada među decom - pa '/profile/edit' počne da završava
  // na catch-all ruti, a ništa u diff-u ne pokazuje zašto.
  {
    path: 'profile/edit',
    title: 'Izmeni profil',
    canActivate: [authGuard],
    loadComponent: () => import('./features/profile/profile-edit').then((m) => m.ProfileEdit),
  },
  {
    path: 'profile',
    title: 'Profil',
    canActivate: [authGuard],
    loadComponent: () => import('./features/profile/profile-home').then((m) => m.ProfileHome),
  },
  {
    path: 'history',
    title: 'Istorija',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/history/training-history').then((m) => m.TrainingHistory),
  },
  {
    path: 'settings',
    title: 'Podešavanja',
    canActivate: [authGuard],
    loadComponent: () => import('./features/profile/settings-page').then((m) => m.SettingsPage),
  },
  {
    path: 'exercises',
    title: 'Vežbe',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/exercises/exercise-catalog').then((m) => m.ExerciseCatalog),
  },
  {
    path: 'onboarding',
    title: 'Poznati maksimumi',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/onboarding/one-rep-max-setup').then((m) => m.OneRepMaxSetup),
  },
  {
    path: 'templates',
    title: 'Moji šabloni',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/templates/custom-templates').then((m) => m.CustomTemplates),
  },
  {
    // Ekran treninga se pravi iznova za svaki trening (SessionRouteReuseStrategy).
    path: SESSION_ROUTE_PATH,
    title: 'Trening po planu',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/workout/workout-session').then((m) => m.WorkoutSession),
  },
  {
    path: '**',
    redirectTo: 'workout',
  },
];
