# AI triage and recommendations

From the repository root, run:

```powershell
$env:DemoMode = 'true'
dotnet run --project .\backend\HumanitarianCrisis.Api.csproj --no-launch-profile -- --urls http://127.0.0.1:5098
```

Open http://127.0.0.1:5098. Load the sample request and submit it. The assessment
suggests a Critical priority for the trapped people scenario. Choose Override,
set High, enter a reason, and save. Audit history retains the original
recommendation and the coordinator decision.

This training demo runs separately from live operations: it uses built-in
synthetic scenarios, a simulated coordinator and a local JSON file under
`%LOCALAPPDATA%\HUMANAID`. It does not access SQL Server or allocate resources.
The live coordinator workflow is the authenticated **AI triage review** page.

## Live recommendations

The authenticated `GET /api/triage/{requestId}/recommendations` endpoint ranks
current operational records without reserving or changing them:

- Resources must be active, match the request type and unit, and have positive
  stock. Ranking considers remaining quantity and structured GN/district or
  recorded location labels. The database has no common coordinates for every
  request and stock location, so the endpoint does not claim a travel distance.
- Shelter suggestions are limited to shelter requests with open capacity. The
  ranking considers remaining people, recorded locality and suitability terms
  in the request and shelter accessibility notes. Unlisted facilities are
  treated as unconfirmed, not assumed to be available.
- Volunteer suggestions require a verified, available profile, a matching
  category skill and no unfinished assignment. Location is ranked from recorded
  district labels.

Each suggestion includes a score and reasons. Scores are deterministic ranking
signals, not probabilities. They do not execute actions. A staff coordinator
must approve a triage assessment before resources can be allocated, people
placed in shelters, or volunteers assigned. Dispatch remains a separate
authorized action after allocation.

Possible-duplicate checks compare recent requests with similar Unicode words in
the same crisis, reported location or GN division. Quantity and unit differences
do not rule out a match. Similarity is only a review prompt: distinct needs can
have similar wording, so a coordinator must confirm before acting.

## Priority assessment and languages

The live rules-based assessment uses request type, reported impact and
English-language emergency phrases, plus a limited set of Sinhala and Tamil
signals. Sinhala/Tamil input is accepted and Unicode text is compared directly;
recognized local-language signals are flagged for verification. Uncertain or
denied local-language life-threat phrases do not add threat points. Language
coverage is intentionally limited, and the rule set is not a trained or
validated predictive model. Every suggested priority needs human review.

The local training demo remains English-only. Its demo rules are intentionally
separate from the live assessment, and past records retain their original
method/result.

## Assessment rules

The demo assessor scores request type, scale and English text signals. It
recognizes common ways of expressing a denial or uncertainty. A denied threat
contributes no points. A possible threat to life is flagged for verification at
High or above. These are heuristic labels, not probabilities or verified facts.
Earlier assessments keep the method and result that were saved at the time.

From another PowerShell terminal, run
`powershell -ExecutionPolicy Bypass -File .\tests\Test-TriageAssessment.ps1`
against a disposable demo server to check the regression examples.
