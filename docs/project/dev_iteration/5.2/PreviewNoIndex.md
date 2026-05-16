# Preview NoIndex - Vercel e Cloudflare

Data: 2026-05-16

## Scopo

Chiarire cosa significa operativamente rendere i preview deploy `noindex` e come applicare questa regola in una strategia compatibile con Vercel e Cloudflare.

## Definizione

Un preview deploy `noindex` e un ambiente pubblicamente raggiungibile via browser, ma che non deve essere indicizzato dai motori di ricerca.

Esempi tipici:

- `https://cinebase-git-feature-x-abc123.vercel.app`
- `https://feature-x.cinebase.pages.dev`

Questi ambienti servono per:

- verifica funzionale;
- review di branch;
- QA manuale;
- controlli visuali o smoke test.

Non devono servire per:

- indicizzazione Google/Bing;
- pubblicazione SEO;
- diffusione di URL canoniche;
- generazione o pubblicazione della sitemap di produzione.

## Obiettivo pratico

Il preview deve essere:

- visitabile dagli sviluppatori e revisori;
- escluso dall'indice dei motori di ricerca;
- distinguibile in modo chiaro dalla produzione;
- incapace di presentarsi come fonte canonica pubblica del sito.

## Regole operative

## 1. `robots.txt` bloccante

Ogni preview deve servire un `robots.txt` di questo tipo:

```txt
User-agent: *
Disallow: /
```

Questo comunica ai crawler che il sito non deve essere esplorato o indicizzato.

## 2. Meta robots o header `X-Robots-Tag`

Ogni pagina preview dovrebbe anche restituire una di queste protezioni aggiuntive.

### Opzione HTML

```html
<meta name="robots" content="noindex, nofollow">
```

### Opzione header HTTP

```txt
X-Robots-Tag: noindex, nofollow
```

Best practice consigliata:

- usare entrambe quando praticabile;
- almeno una protezione deve essere sempre presente in preview.

## 3. Nessuna sitemap di produzione

Il preview non deve pubblicare la sitemap canonica del sito live.

Opzioni accettabili:

- non servire `sitemap.xml`;
- servire una sitemap vuota o irrilevante per l'indice;
- servire un `robots.txt` che già la rende inutile tramite `Disallow: /`.

La raccomandazione più semplice è:

- preview con `robots.txt` bloccante;
- niente riferimento alla sitemap di produzione.

## 4. Canonical non preview-self

Le preview non devono dichiarare se stesse come origine canonica pubblica del sito.

Comportamento consigliato:

- in preview, canonical verso il dominio di produzione solo se questo non crea incoerenze funzionali nei test;
- in alternativa, omettere o neutralizzare la rilevanza SEO del preview tramite `noindex` forte.

Per la 5.2 la regola più pragmatica è:

- preview `noindex` di default;
- niente trattamento dei preview come ambienti SEO canonici.

## Perché è importante

Se non si blocca l'indicizzazione dei preview, si rischia di:

- far entrare URL temporanee nell'indice;
- generare contenuti duplicati rispetto alla produzione;
- esporre branch o versioni incomplete come pagine scopribili;
- perdere controllo su quali URL vengano considerate autorevoli dai crawler.

## Strategia produzione vs preview

| Ambiente | Indicizzazione | `robots.txt` | Meta/header robots |
| --- | --- | --- | --- |
| Produzione | sì | consente crawl controllato | coerenti con pagina |
| Preview | no | `Disallow: /` | `noindex, nofollow` |

## Esempio di flusso decisionale

```mermaid
flowchart TD
  A[Deploy in corso] --> B{Ambiente produzione?}
  B -->|Si| C[Genera robots e sitemap di produzione]
  B -->|No, preview| D[Genera robots preview Disallow all]
  D --> E[Imposta noindex e nofollow]
```

## Esempio pratico per Vercel

### Strategia semplice

- build di produzione: genera asset SEO normali;
- build preview: genera `robots.txt` bloccante e metadata `noindex`.

### Esempio concettuale

`robots.txt` generato in preview:

```txt
User-agent: *
Disallow: /
```

Meta robots inserito nei template preview:

```html
<meta name="robots" content="noindex, nofollow">
```

## Esempio pratico per Cloudflare Pages

La logica resta la stessa:

- produzione: asset SEO pubblici normali;
- preview branch: asset con `robots.txt` bloccante e `noindex`.

La differenza e solo nella pipeline o nel meccanismo con cui si decide se il deploy e preview o produzione.

## Cosa non significa `preview noindex`

Non significa:

- bloccare l'accesso umano al sito;
- richiedere autenticazione obbligatoria sul preview;
- impedire i test manuali;
- impedire i fetch API o i controlli funzionali.

Significa solo:

- non rendere il preview candidabile all'indicizzazione.

## Raccomandazione 5.2

Per CineBase la regola deve essere:

1. produzione indicizzabile e con artefatti SEO completi;
2. preview sempre `noindex` di default;
3. nessuna eccezione implicita o automatica che renda indicizzabili i deploy temporanei.

## Riferimenti

- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
