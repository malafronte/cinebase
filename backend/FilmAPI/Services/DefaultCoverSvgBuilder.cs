namespace FilmAPI.Services;

internal static class DefaultCoverSvgBuilder
{
    public static string Build()
    {
        return """
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 600 900" role="img" aria-labelledby="title desc">
  <title>CineBase Default Cover</title>
  <desc>Placeholder cover for seeded films without a dedicated poster.</desc>
  <defs>
    <linearGradient id="bg" x1="0" x2="1" y1="0" y2="1">
      <stop offset="0%" stop-color="#0f172a"/>
      <stop offset="100%" stop-color="#1e293b"/>
    </linearGradient>
    <linearGradient id="accent" x1="0" x2="1" y1="0" y2="1">
      <stop offset="0%" stop-color="#f59e0b"/>
      <stop offset="100%" stop-color="#fbbf24"/>
    </linearGradient>
  </defs>
  <rect width="600" height="900" fill="url(#bg)"/>
  <circle cx="505" cy="115" r="165" fill="#ffffff" fill-opacity="0.05"/>
  <circle cx="90" cy="800" r="140" fill="#ffffff" fill-opacity="0.04"/>
  <rect x="86" y="110" width="428" height="540" rx="28" fill="#020617" fill-opacity="0.32" stroke="#f8fafc" stroke-opacity="0.12"/>
  <rect x="130" y="176" width="340" height="250" rx="20" fill="url(#accent)" fill-opacity="0.18"/>
  <path d="M220 250h50c11 0 20 9 20 20v63c0 11-9 20-20 20h-50c-11 0-20-9-20-20v-63c0-11 9-20 20-20zm110 0h50c11 0 20 9 20 20v63c0 11-9 20-20 20h-50c-11 0-20-9-20-20v-63c0-11 9-20 20-20z" fill="#f8fafc" fill-opacity="0.9"/>
  <path d="M195 490h210c15 0 27 12 27 27v10c0 15-12 27-27 27H195c-15 0-27-12-27-27v-10c0-15 12-27 27-27z" fill="#f8fafc" fill-opacity="0.12"/>
  <path d="M168 718h264" stroke="#fbbf24" stroke-width="18" stroke-linecap="round"/>
  <path d="M206 768h188" stroke="#f8fafc" stroke-opacity="0.38" stroke-width="14" stroke-linecap="round"/>
  <text x="300" y="610" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="56" font-weight="700" fill="#f8fafc">CineBase</text>
  <text x="300" y="674" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="24" letter-spacing="4" fill="#cbd5e1">POSTER PLACEHOLDER</text>
</svg>
""";
    }
}
