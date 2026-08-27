// Development environment (the default).
// Swapped out for environment.prod.ts on production builds via the
// `fileReplacements` entry in angular.json.
export const environment = {
  production: false,
  // Absolute, because `ng serve` (:4200) and the API (:5151) are genuinely
  // different origins during local development.
  tpBaseUrl: 'http://localhost:5151/api',
};
