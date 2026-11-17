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
