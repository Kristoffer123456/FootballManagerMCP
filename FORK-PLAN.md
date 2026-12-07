# Plan for vår fork av MCPFM

Fork: https://github.com/Kristoffer123456/FootballManagerMCP
Remotes: `origin` (vår fork), `upstream` (FootballManagerMCP/FootballManagerMCP), `vinicius` (viniciuscffreitas/FootballManagerMCP)

## Utgangspunkt
- Bygger på **upstream** (vedlikeholdt, CI, gjennomgått). Henter oppdateringer derfra jevnlig.
- `vinicius` brukes bare som kilde: vi tar inn kode bit for bit, med gjennomgang, ikke en hel sammenslåing.
  Den har 220 commits som aldri er synket med upstream og overlapper med upstreams nyere arbeid (f.eks. `get_finances`).

## Forutsetninger før noe kan testes
1. .NET 10 SDK (maskinen har bare 8.0).
2. BepInEx 6.0.0-be.791 IL2CPP i FM27-mappen (ikke i standard Steam-sti, så `-p:FM27Dir=...` må settes).
3. En kopi av Brann-lagringen til testing. Aldri test skriveverktøy på den ekte karrieren.

## Fase 1: Sikring (egne endringer)
- Begrens `AllowedHosts` i API-et til `localhost;127.0.0.1` (stopper DNS-rebinding).
- Merk alle verktøy med ReadOnly/Destructive-hint.
- Krev at `apply=true` bare godtas med et token fra en nylig prøvekjøring med samme argumenter.

## Fase 2: Lesverktøy fra vinicius (lav risiko)
Kontrakter, styret, skader/tilgjengelighet, terminliste, tabell, nyheter, ungdom/utlån, støtteapparat, overgangsaktivitet, dødballer, garderobemiljø.

## Fase 3: Skriveverktøy fra vinicius (høy verdi, høy risiko)
Med plugin-endepunktene de trenger (`/click`, `/newsaction`, `/openpanel`, `/contextaction`, panelreplay):
- `make_transfer_offer`, `negotiate_contract`, `manage_player_exit`, `release_player`
- `manage_staff` (ansette/si opp støtteapparat)
- `reply_to_message`, `answer_board`, `request_from_board`

**Hovedproblem:** disse finner menyvalg og knapper på **teksten** i spillet, og koden kjenner bare portugisisk og engelsk
(f.eks. "Fechar Acordo", "Transfer status"). Med FM på norsk virker de ikke. Valg:
**Bestemt (2026-12-07):** FM kjøres på norsk. Vi legger inn norske (bokmål) tekster, hentet fra spillet,
samlet i én tabell per språk i stedet for spredt i koden.

### Tekster som må oversettes (kartlagt 2026-12-07)
Det meste finner menyvalg via ActionID-er og knapper via element-id, og er språknøytralt. Bare disse matcher på tekst:

| Effekt | Fil (vinicius/main) | pt-BR | bokmål (hentet fra spillet 18.7.2028) |
|---|---|---|---|
| Stopper | Infra/Constants/TransferConstants.cs:58 | Fazer Proposta | **Legg inn bud** (handlingsknapp til høyre i budvinduet, ved «Foreslå vilkår» og «Bruk <sportsdirektør>s forslag») |
| Stopper | TransferConstants.cs:59 | Finalizar Promessas | **Gjennomfør løfter** (side «Løfter») |
| Stopper | TransferConstants.cs:60 | Negociar Contrato | **Forhandle om kontrakt** |
| Stopper | TransferConstants.cs:61 | Fechar Acordo | **Sluttfør avtale** (bekreftet for spillerkontrakt; «Avlys forhandlinger» under) |
| Stopper | Infra/Clients/SetPiecesBridgeClient.cs:91 | Tornar Capitão | ikke funnet: finnes ikke i spillermenyen (Tropp, Taktikk, profil) |
| Stopper | SetPiecesBridgeClient.cs:96 | Tornar Vice-capitão | ikke funnet |
| Stopper | TransferConstants.cs:47-48 | regex `MI\|mil`, desimal "." | **Kr 5mill**, **Kr 5,25mill**, **Kr 200 000** (komma som desimal, "mill" uten mellomrom, mellomrom som tusenskille) |
| Svekket | Infra/Constants/BoardEditingConstants.cs:43-44 | Orçamento salarial / de transferências | **Lønninger** / **Overganger** (dialogen «Budsjettendringer») |
| Svekket | BoardEditingConstants.cs:64 | Sair da reunião | ikke hentet (vises bare i styremøte) |
| Svekket | Infra/Constants/ConversationConstants.cs:47-48 | Linguagem corporal: / Encerrar conversa | ? / trolig **Avslutt prat** (sett i agentsamtale, samme korttype må bekreftes) |
| Svekket | App/Services/PlayerExitService.cs:324-329 | Situação de transferência / de empréstimo | **Overgangsstatus** / **Utlånsstatus** |
| | | Na lista | **Transferlistet** |
| | | Sem situação | **Ingen status definert** (begge menyer) |
| | | Disponível / Indisponível | **Tilgjengelig for lån** / **Ikke tilgjengelig for lån** |
| Svekket | Domain/Finances/DisplayCurrency.cs:79 | krever valutasymbol foran tallet | **Kr 46 209 632 p/å**, **Kr 6 358 709**: symbol foran, ok |

Andre norske menytekster sett: «Overgang» (undermeny), «Bestem overgangsstatus», «Valg for overgangsbud»,
«Kom med et bud» (åpner budvinduet), «Diskuter ny kontrakt med agenten», «Avtalt spilletid»,
Kontrakt-undermenyen: «Innled kontraktsforhandlinger», «Tillat at sportsdirektøren forhandler kontrakt», «Slipp på fri transfer», «Gjensidig oppsigelse».
FM27 har en agentsamtale før kontrakten («Diskuter ny kontrakt med agenten»), med svarene «Vær enig», «Bestrid» og «Utsett».
Budvinduets +-knapp gikk fra Kr 5mill til Kr 5,25mill (steg ca. 250 000 ved dette nivået).

Pass på: regexen `mil\b` kan treffe inni "mill" og gi feil beløp. Skriv den om for NOK.
Sjekk i spillet: at squad-status-menyen og kontraktens "avtalt spilletid" bruker samme ordlyd på norsk.

Overgangsbudet trykker også på +/- (R$10 mil per trykk i hans spill), så steglengden må sjekkes for NOK.

## Fase 4: Brann-tilpasning
Vår egen skill for Brann-karrieren (budsjett, norske talenter, speiderfokus), i stedet for viniciuss Santos-guide.
