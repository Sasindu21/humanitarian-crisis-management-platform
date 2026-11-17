param([string]$BaseUrl = 'http://127.0.0.1:5098')

$ErrorActionPreference = 'Stop'
$api = "${BaseUrl}/api/demo/requests"
$scenarios = @(
    @{ Text = 'No one is currently trapped. Water deliveries are scheduled.'; Category = 'Water'; Expected = 'Low'; Verify = $false }
    @{ Text = 'A resident might be trapped inside a home.'; Category = 'Water'; Expected = 'High'; Verify = $true }
    @{ Text = 'No one is trapped. Another report says two residents are trapped.'; Category = 'Rescue'; Expected = 'Critical'; Verify = $true }
    @{ Text = 'No one is trapped, but one person is not breathing.'; Category = 'Rescue'; Expected = 'Critical'; Verify = $true }
    @{ Text = 'There is no food and two residents are trapped.'; Category = 'Food'; Expected = 'Critical'; Verify = $false }
    @{ Text = 'Six people are trapped upstairs. Rising water has blocked the exit.'; Category = 'Rescue'; Expected = 'Critical'; Verify = $false }
)

foreach ($case in $scenarios) {
    $body = @{
        category = $case.Category
        location = 'Synthetic test'
        description = $case.Text
        people = 6
    } | ConvertTo-Json -Compress
    $request = Invoke-RestMethod -Uri $api -Method Post -ContentType 'application/json' -Body $body
    $result = $request.recommendation
    if ($result.priority -ne $case.Expected -or $result.needsVerification -ne $case.Verify -or $result.method -ne 'rules-v2') {
        throw "Unexpected assessment for '$($case.Text)': $($result | ConvertTo-Json -Compress)"
    }
}

"Passed $($scenarios.Count) assessment scenarios."
