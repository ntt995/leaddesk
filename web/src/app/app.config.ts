import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { authInterceptor, provideAuth, withAppInitializerAuthCheck } from 'angular-auth-oidc-client';
import { routes } from './app.routes';
import { authConfig } from './auth/auth.config';
import { unauthorizedInterceptor } from './auth/unauthorized.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Completes a sign-in callback (or restores the session) before the first route runs.
    provideAuth({ config: authConfig }, withAppInitializerAuthCheck()),
    provideHttpClient(withFetch(), withInterceptors([authInterceptor(), unauthorizedInterceptor])),
    provideRouter(routes, withComponentInputBinding()),
  ],
};
