import { OpenIdConfiguration } from 'angular-auth-oidc-client';

/**
 * Sign-in through the local Keycloak realm: Authorization Code + PKCE, public client.
 * Local development values; Feature 9 (one-command local run) revisits them for Compose.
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
