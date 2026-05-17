# README_AGENT_5.2

Briefing rapido da far leggere a un agent prima di iniziare qualunque attività dell'iterazione 5.2.

## Documenti da leggere sempre

1. `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
2. `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`
3. `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
4. `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
5. `docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md`
6. `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`
7. `docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md`
8. `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
9. `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
10. `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`
11. `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
12. `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
13. `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`
14. `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`
15. `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
16. `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
17. `docs/project/dev_iteration/5.2/PreviewNoIndex.md`

## Direzione vincolante della 5.2

- target API-first;
- browser -> backend diretto come modello canonico;
- frontend static-first;
- backend canonical-only;
- rimozione completa del compat layer legacy;
- `FRONTEND_PUBLIC_BASE_URL` separato da `CORS_ALLOWED_ORIGINS`;
- same-origin proxy o edge rewrite ammessi solo come opzione infrastrutturale, non come target di prodotto;
- SEO edge-compatible con `robots.txt` e `sitemap.xml` generati in pipeline;
- prerender build-time per i detail pubblici;
- preview deploy `noindex` di default.

## Cose da non fare

- non reintrodurre alias legacy o redirect `.html` come soluzione permanente;
- non assumere che `frontend/CineBase.Web/Program.cs` debba restare il proxy applicativo del sistema;
- non proporre come soluzione canonica il modello hosted-first della 5.1;
- non lasciare CORS come dettaglio secondario o implicito;
- non legare la SEO di produzione al rendering request-time del frontend hosted;
- non trattare preview Vercel/Cloudflare come ambienti indicizzabili.

## Priorità tecniche da preservare

1. chiarezza architetturale prima della retrocompatibilità non richiesta;
2. superfici canoniche prima dei fallback legacy;
3. configurazione esplicita prima delle assunzioni implicite di ambiente;
4. SEO build-time e provider-agnostic prima di soluzioni hosted-only o provider-specifiche;
5. deploy edge/static reale come opzione praticabile, non solo documentata.

## Output atteso da un agent 5.2

Ogni proposta o implementazione dovrebbe essere coerente con questi obiettivi:

- meno responsabilità in `frontend/CineBase.Web/Program.cs`;
- meno compat layer legacy nel frontend e nel backend;
- più chiarezza su `/api`, `/media`, CORS e configurazione runtime;
- più portabilità verso Vercel/Cloudflare;
- più coerenza SEO tra produzione, prerender e preview.

## Prompt consigliato per avvio task

```text
Prima di iniziare leggi questi documenti e usali come fonte autorevole:
- docs/project/dev_iteration/5.2/PianoDiLavoro.md
- docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md
- docs/project/dev_iteration/5.2/DecisioneArchitetturale.md
- docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md
- docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md
- docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md
- docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md
- docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md
- docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md
- docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md
- docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md
- docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md
- docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md
- docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md
- docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md
- docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md
- docs/project/dev_iteration/5.2/PreviewNoIndex.md

Lavora in coerenza con la direzione 5.2:
- target API-first
- browser -> backend diretto come modello canonico
- frontend static-first
- backend canonical-only
- rimozione completa del compat layer legacy
- SEO edge-compatible con pipeline + prerender build-time
- preview deploy noindex

Non proporre o introdurre soluzioni che riportino il progetto verso il modello hosted/proxy della 5.1 come target finale.
```
