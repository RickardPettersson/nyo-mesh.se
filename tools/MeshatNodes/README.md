# meshat-nodes

Konsolapplikation (.NET 10) som hämtar mesh-noder från
[MeshCore Beacon API](https://beacon.meshat.se/swagger/index.html) och listar de
vars namn börjar med `SE-NYO-`, dvs. noderna i Nyköpings-nätverket.

## Köra

```bash
cd tools/MeshatNodes
dotnet run
```

Med flaggor krävs `--` före dem, annars tolkar `dotnet run` dem själv:

```bash
dotnet run -- --type repeater --verbose
```

## Flaggor

| Flagga | Beskrivning |
| --- | --- |
| `-p, --prefix <text>` | Namnprefix att filtrera på (standard `SE-NYO-`) |
| `-f, --format <format>` | `table` (standard), `json` eller `csv` |
| `-o, --output <fil>` | Skriv resultatet till fil i stället för stdout |
| `-t, --type <typ>` | `companion`, `repeater`, `room_server` eller `sensor` |
| `--neighbors` | Ta med varje nods kända grann-ID:n |
| `--skip-stale` | Hoppa över noder som API:t markerar som stale |
| `--page-size <n>` | Noder per API-anrop, 1–200 (standard 200) |
| `--timeout <sek>` | HTTP-timeout per anrop (standard 30) |
| `--base-url <url>` | API-bas (standard `https://beacon.meshat.se/api/v1`) |
| `--api-key <nyckel>` | Operatörsnyckel, läses annars från `MESHAT_API_KEY` |
| `-v, --verbose` | Logga API-anropen till stderr |
| `-h, --help` | Visa hjälpen |

Resultatet går till stdout och statusrader till stderr, så `--format csv > noder.csv`
ger en ren fil. CSV använder komma som avgränsare och UTF-8 utan BOM.

## Så fungerar hämtningen

`GET /api/v1/nodes` tar en `name`-parameter som gör **partiell** matchning var som
helst i namnet, så appen skickar prefixet dit för att slippa hämta hela nätverket
och filtrerar sedan själv på att namnet verkligen *börjar* med prefixet.

Endpointen är cursor-paginerad: svaret innehåller `hasMore` och `nextCursor`
(`last_seen` i epoch-ms för sista posten), och appen följer kedjan till
`hasMore` blir `false`. Dubbletter mellan sidor filtreras på nod-ID, och en cursor
som inte rör sig avbryter pagineringen.

Anropen behöver ingen autentisering. `--api-key` finns för de endpoints som kräver
en operatörsnyckel (`Authorization: Bearer <nyckel>`).

Transienta fel (timeout, 429, 5xx) görs om upp till tre gånger med ökande fördröjning.

## Exitkoder

| Kod | Betyder |
| --- | --- |
| 0 | OK (även när inga noder matchade) |
| 1 | Nätverks-, API- eller filfel |
| 2 | Felaktiga argument |

## Filer

```
Program.cs       Argument -> hämtning -> filtrering -> utskrift
CliOptions.cs    Kommandoradsflaggor och hjälptext
BeaconClient.cs  HTTP mot /nodes, paginering och omförsök
Models.cs        Page<T>, NodeSummary, NodeIata
Formatters.cs    Tabell-, JSON- och CSV-utskrift
```
