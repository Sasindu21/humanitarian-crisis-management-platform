# AI triage demo

From the repository root, run:

```powershell
$env:DemoMode = 'true'
dotnet run --project .\backend\HumanitarianCrisis.Api.csproj --no-launch-profile -- --urls http://127.0.0.1:5098
```

Open http://127.0.0.1:5098. Load the sample request and submit it. The assessment
suggests a Critical priority for the trapped people scenario. Choose Override,
set High, enter a reason, and save. Audit history retains the original
recommendation and the coordinator decision.

The ASP.NET API runs a rule-based English assessment and stores demo requests
and reviews in a local JSON file under %LOCALAPPDATA%\HUMANAID. The demo uses a
simulated coordinator. Production coordinator authentication and SQL Server
persistence are outside demo mode. Use synthetic requests in this demo.

## Assessment rules

The assessor scores request type, scale and English text signals. It recognizes
common ways of expressing a denial or uncertainty. A denied threat contributes
no points. A possible threat to life is flagged for verification at High or
above. These are heuristic labels, not probabilities or verified facts.
Earlier assessments keep the method and result that were saved at the time.

From another PowerShell terminal, run
`powershell -ExecutionPolicy Bypass -File .\tests\Test-TriageAssessment.ps1`
against a disposable demo server to check the regression examples.
