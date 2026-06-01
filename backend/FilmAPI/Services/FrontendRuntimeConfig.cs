namespace FilmAPI.Services;

public sealed record FrontendRuntimeConfig(
    string StripePublishableKey,
    bool StripeCheckoutEnabled,
    string PrivacyPolicyVersion,
    string TermsConditionsVersion,
    string CookiePolicyVersion,
    bool LegalDpoEnabled
);
