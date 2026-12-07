import { OpenIdConfiguration } from 'angular-auth-oidc-client';

/**
 * Sign-in through the local Keycloak realm: Authorization Code + PKCE, public client.
 * The same values serve `npm start` and the Compose stack: Keycloak's issuer is pinned to
 * http://localhost:8080 in both, and the app is served from http://localhost:4200.
 */
export const authConfig: OpenIdConfiguration = {
  authority: 'http://localhost:8080/realms/leaddesk',
  clientId: 'leaddesk-web',
  redirectUrl: window.location.origin,
  postLogoutRedirectUri: window.location.origin,
  // No offline_access: an ordinary refresh token ends with the Keycloak session on sign-out.
  scope: 'openid profile email',
  responseType: 'code',
  silentRenew: true,
  useRefreshToken: true,
  // The library's interceptor attaches the access token only to these URLs.
  secureRoutes: ['/api'],
  // A callback that fails validation lands here instead of retrying sign-in in a loop.
  unauthorizedRoute: '/sign-in-failed',
};
