# Keep the previous smoke-test entry point. The compiled test covers all five step item types.
dotnet run --project "$PSScriptRoot/StepClipboard.Smoke" -p:Platform=x64
if ($LASTEXITCODE -ne 0) { throw 'Step clipboard regression test failed.' }