# Contoso Retail — Universal Access Graph Demo

A mock company seeded into the `TrueAccess` graph model, run as a console app.
No visualization yet by design — this is purely about proving the data is
stored, connected, and queryable. `dotnet run` prints the story straight to
the console.

## Run it

```bash
cd TrueAccess
dotnet run
```

Uses EF Core's InMemory provider (already referenced in the `.csproj`) — no
database server needed, and the graph is rebuilt fresh every run.

## What it seeds

- **1 Organization root** — Contoso Retail
- **7 Namespaces (systems of record)** — Workday, Active Directory, OpenShift,
  a SQL Server discovery source, the custom eShop-style app's own code
  analysis, an access/usage log correlation source, and the enterprise CMDB root
- **6 employees**, each with a Workday HR record, an AD account, a corporate
  laptop, and AD group memberships
- **A storefront microservice chain** — WebApp (BFF) → Catalog.API /
  Ordering.API / Identity.API — on 2 SQL Server instances hosting CatalogDb /
  OrderingDb / IdentityDb
- **6 products in CatalogDb**, 2 flagged sensitive (an unreleased SKU, a
  supplier cost sheet)
- **7 observed VIEWS edges** — who actually looked at which product, at what
  confidence

## What the console output demonstrates

1. **Raw counts** — namespaces / nodes / edges, current vs. superseded.
2. **Who is viewing the sensitive products** — cross-references every `VIEWS`
   edge into a flagged-sensitive product against `SG-Merchandising-SensitiveData`
   membership. One entry (a support contractor) is a verified view with **no**
   group membership backing it — the exact kind of mismatch this graph exists
   to surface.
3. **Adaptive trust in action** — Catalog.API's two node versions side by
   side: `Low/Opaque/AssumedMaxExposure` (as first discovered) superseded by
   `Verified/AgentSourceAnalysis` (after the AI agent parsed its source) —
   the append-only ledger, not a destructive update.
4. **Blast radius** — a 4-hop traversal from the contractor's laptop, showing
   it can structurally reach as far as the product catalog.

## Progress checklist

Built so far:

- [x] Stage 1 — Organization root + 7 namespaces
- [x] Stage 2 — Employees, AD accounts, laptops, security groups
- [x] Stage 3 — Storefront microservices, SQL Server fleet, Catalog.API's
      Low→Verified trust upgrade
- [x] Stage 4 — Products in CatalogDb (2 flagged sensitive)
- [x] Stage 5 — VIEWS edges (content movement), including the unauthorized
      contractor view
- [x] Console report: counts, sensitive-view audit, trust upgrade, blast radius

Not built yet — ask for any of these in a follow-up turn and point at this
checklist + `Seeding/GraphSeeder.cs`'s stage comments, no need to re-paste the
whole context:

- [ ] Stage 6 — Basket.API + Redis/session state, and Ordering content
      (orders, order lines) with their own VIEWS-style access edges
- [ ] Stage 7 — Badge/physical access (office entry) linked to laptop use,
      for a badge-swipe-then-network-access correlation story
- [ ] Stage 8 — More employees per department (currently 6 total) and a
      second business unit, to make blast-radius queries less trivial
- [ ] Stage 9 — Agent-analyze Ordering.API and Identity.API the same way
      Catalog.API was (Low → Verified), to show the upgrade path isn't a
      one-off
- [ ] Stage 10 — First-class "System" nodes (not just Namespaces) so
      `Contoso Retail --OWNS--> Workday` becomes a traversable edge, not
      just shared namespace metadata
- [ ] Stage 11 — Swap `UseInMemoryDatabase` for SQLite so the seed persists
      across runs instead of rebuilding every time
- [ ] Stage 12 — Visualization (explicitly deferred per your request)

## Known simplifications (worth knowing before you extend this)

- **`Properties` values come back as `JsonElement` after a save/reload**,
  not their original CLR type — this is `System.Text.Json`'s default
  behavior for a `Dictionary<string, object?>`, not just for nested
  objects. `Program.cs`'s `IsSensitiveProduct` helper shows the pattern
  (`JsonElement.ValueKind`); reuse it rather than casting directly to `bool`/`decimal`.
- **Only Catalog.API demonstrates the confidence upgrade lifecycle.** The
  other microservices sit at a single steady tier. Stage 9 above is the
  template for repeating it.
- **Edges generally aren't re-versioned when their endpoint node is.** Where
  Catalog.API gets a second version, I also added a second version of the
  edges that touch it (routing + DB access) so nothing points at a stale
  node — but that's manual per-relationship, not automatic. A production
  ingestion pipeline would need a policy for this (e.g., cascade a new edge
  version whenever either endpoint gets one).
- **`GraphNode.IsCurrentlyValid` / `GraphEdge.IsCurrentlyValid` only check
  `ValidTo`**, not `ValidFrom <= now`. Harmless here since every seeded
  timestamp is already in the past, but worth a guard if you ever seed
  future-dated facts.

## Build note

I couldn't run `dotnet build` in this environment (no .NET SDK installed,
and no NuGet access even if there were) — the code was written and reviewed
by hand rather than compiler-verified. Run `dotnet run` locally first; if
anything doesn't compile, paste the error back and I'll fix it directly.
