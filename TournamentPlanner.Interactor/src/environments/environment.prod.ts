// Production environment.
// The API is served from the SAME origin as this bundle: the ASP.NET host
// serves the compiled app out of wwwroot and exposes the API under /api.
//
// Keeping this relative matters for more than tidiness - it makes the auth
// cookie a first-party cookie. An absolute cross-domain URL would make it
// third-party, which Safari and Firefox block, breaking login. It also lets the
// same artifact run on localhost, *.onrender.com, or a custom domain unchanged.
export const environment = {
  production: true,
  tpBaseUrl: '/api',
};
