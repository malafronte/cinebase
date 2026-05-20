# Review Critica - Proposta Pricing Seat-Based 5.3

Data: 2026-05-20
Stato: **Review critica preventiva**

---

## 1. Scopo

Identificare in anticipo i rischi, le ambiguità residue e i punti di possibile rework della proposta `SeatCategory + ShowSeatPrice`, prima di entrare in implementazione.

Questo documento adotta un taglio da code review o design review: i punti critici vengono elencati per severità, con una raccomandazione concreta per ridurre il rischio.

---

## 2. Finding 1 - `SeatCategory` su `SalaPosto` non rende la piantina immutabile per show

Severità: alta

Problema:

- `SalaPosto` appartiene alla sala, non allo show;
- se un operatore cambia la categoria di un posto nella sala, il cambiamento si riflette potenzialmente su tutti gli show futuri che usano quella piantina.

Impatto:

- rischio di incoerenza tra listino show e posti effettivamente acquistabili;
- possibile comportamento inatteso se si riclassificano posti mentre esistono show futuri già configurati.

Mitigazione raccomandata:

- non introdurre nella 5.3 uno snapshot completo della piantina per show;
- però bloccare o almeno segnalare fortemente la modifica di `SeatCategory` in una sala che ha show futuri e hold o ordini attivi;
- usare gli snapshot prezzo sul hold per proteggere gli ordini in corso.

---

## 3. Finding 2 - tenere `Show.PrezzoBase` troppo a lungo può creare doppia fonte di verità

Severità: alta

Problema:

- dopo l'introduzione di `ShowSeatPrice`, `Show.PrezzoBase` diventa un campo ambiguo;
- alcuni servizi potrebbero continuare a leggerlo per inerzia.

Impatto:

- bug sottili nei totali ordine;
- regressioni future se un nuovo sviluppatore usa il campo legacy pensando che sia ancora canonico.

Mitigazione raccomandata:

- marcare `Show.PrezzoBase` come legacy nel documento e nei commenti di codice dove strettamente necessario;
- sostituire il suo uso in tutti i servizi economici nella stessa tranche di rollout del checkout;
- pianificare la rimozione o la deprecazione forte in una fase successiva, non lasciarlo indefinitamente ambiguo.

---

## 4. Finding 3 - snapshot su `ShowPostoStato` è pragmatico ma non è un vero modello righe ordine

Severità: media

Problema:

- lo snapshot sul hold protegge il prezzo in corso d'acquisto;
- però non crea una vera entità economica intermedia come farebbe una `OrdineRiga`.

Impatto:

- per la 5.3 è accettabile;
- nel lungo periodo, con coupon, promo e loyalty, potrebbe servire una struttura più esplicita per breakdown riga per riga.

Mitigazione raccomandata:

- accettare lo snapshot su `ShowPostoStato` come compromesso 5.3;
- non forzare subito `OrdineRiga`;
- documentare però che l'eventuale evoluzione futura verso sconti complessi potrebbe richiedere una struttura ordine più ricca.

---

## 5. Finding 4 - `Access = -20%` è una decisione business forte

Severità: media

Problema:

- la regola default `Access -20%` è stata chiusa come preferenza progettuale utile;
- però può essere sensibile lato business, regolatorio o operativo in certi contesti reali.

Impatto:

- il default può essere corretto per il progetto, ma non deve trasformarsi in vincolo rigido difficile da cambiare.

Mitigazione raccomandata:

- persistere valori assoluti e non percentuali;
- centralizzare la policy default in un solo punto;
- non distribuire la logica in JS, seeder e mapping vari.

---

## 6. Finding 5 - superfici pubbliche prezzo potrebbero diventare fuorvianti se non migrate insieme

Severità: media

Problema:

- oggi alcune superfici discovery usano ancora `PrezzoBase` e `SupplementoSala` a livello show;
- una parte del frontend potrebbe continuare a comunicare implicitamente un prezzo unico.

Impatto:

- l'utente vede un prezzo non corrispondente al posto poi selezionato;
- aumenta il rischio di ticket UX e di mismatch percepito.

Mitigazione raccomandata:

- migrare verso `PrezzoMinimo/PrezzoMassimo` almeno nelle superfici dove un prezzo viene mostrato prima della scelta posto;
- se la migrazione completa non entra nella stessa tranche, meglio evitare di esporre un prezzo falso piuttosto che mantenerne uno scorretto.

---

## 7. Finding 6 - editor sale con `Settore` libero resta una fonte di rischio operativo

Severità: media

Problema:

- anche con `SeatCategory`, il testo `Settore` libero può continuare a creare confusione per gli operatori;
- layout e pricing potrebbero divergere in modo poco intuitivo.

Impatto:

- errori di configurazione admin;
- necessità di supporto o manutenzione manuale del seed locale.

Mitigazione raccomandata:

- aggiungere una UI esplicita per `SeatCategory`;
- usare un'autocompilazione iniziale dal settore solo come helper;
- considerare in futuro un vocabolario controllato anche per `Settore`, ma non è indispensabile nella 5.3.

---

## 8. Finding 7 - il seeder va aggiornato insieme al backend, non dopo

Severità: media

Problema:

- il `FilmApiSeeder` oggi genera show e piantine coerenti col vecchio modello;
- se non viene aggiornato insieme alla persistenza, il dataset locale rischia di diventare parzialmente incoerente.

Impatto:

- test manuali falsati;
- debugging più difficile;
- regressioni mascherate da dati seedati incompleti.

Mitigazione raccomandata:

- trattare l'aggiornamento del seeder come parte della tranche core, non come follow-up opzionale;
- aggiungere almeno un test o una verifica che garantisca la presenza di `ShowSeatPrice` per gli show seedati.

---

## 9. Finding 8 - l'attuale suite test è ampia, ma il blast radius del change è molto grande

Severità: media

Problema:

- il cambiamento tocca modello, DTO, checkout, ticket, programmazione, admin e seeder;
- molti test esistenti potrebbero fallire in modo trasversale anche per un solo campo cambiato.

Impatto:

- rischio di girare molte ore in fix di compatibilità senza sapere se il problema è nel design o solo nella transizione del contratto.

Mitigazione raccomandata:

- implementare in tranche piccole e verificabili;
- tenere verdi prima i test di dominio e poi quelli di superficie;
- non mischiare nella stessa PR rollout dati, UI admin, checkout e discovery pubblica se il diff diventa ingestibile.

---

## 10. Raccomandazione critica finale

La proposta è buona e coerente con l'evoluzione desiderata, ma per ridurre il rework bisogna rispettare quattro discipline operative:

1. Unica fonte canonica del listino: `ShowSeatPrice`, non `Show.PrezzoBase`.
2. Prezzo congelato in fase di acquisto: snapshot su `ShowPostoStato` e poi su `Biglietto`.
3. Seeder e CRUD admin allineati nella stessa tranche.
4. Nessuna superficie utente che continui a comunicare un prezzo unico scorretto dopo il rollout seat-based.

Se queste quattro discipline vengono rispettate, il rischio residuo è ragionevole e la 5.3 può introdurre il pricing per tipologia posto senza compromettere il percorso futuro verso promozioni, coupon e loyalty.
