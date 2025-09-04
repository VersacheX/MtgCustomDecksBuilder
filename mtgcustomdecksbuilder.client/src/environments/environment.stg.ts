export const environment = {
  production: false,
  staging: true,
  apiUrl: 'http://localhost:5000/api', // or wherever your Docker container exposes the API
  jwtIssuer: 'http://localhost:5000',
  featureFlags: {
    enableExperimentalFeatureX: true
  }
};
