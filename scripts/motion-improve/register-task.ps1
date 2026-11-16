# 밤 작업(nightly.ps1)을 Windows 작업 스케줄러에 등록한다. 지금 사용자로, 로그인해 있을 때 매일 -At 시각에 돈다.
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts\motion-improve\register-task.ps1 -At 03:00
#   확인: Get-ScheduledTask -TaskName noddsay-motion-improve | Get-ScheduledTaskInfo
#   바로 한 번 돌리기: Start-ScheduledTask -TaskName noddsay-motion-improve
#   지우기: Unregister-ScheduledTask -TaskName noddsay-motion-improve -Confirm:$false
# Unity 에디터가 이 프로젝트를 열고 있으면 배치 벤치가 못 돈다. 퇴근할 때 에디터를 닫거나, Logs/motion-improve/config.json "project"에
# 벤치 전용 작업 폴더(git worktree)를 두고 "updateProject": true로 둔다.
param(
    [string]$At = "03:00",
    [string]$TaskName = "noddsay-motion-improve",
    [switch]$CreateMr
)
$ErrorActionPreference = "Stop"
$python = (Get-Command python -ErrorAction Stop).Source
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$script = Join-Path $PSScriptRoot "nightly.ps1"
$taskArgs = "-NoProfile -ExecutionPolicy Bypass -File `"$script`" -Python `"$python`""
if ($CreateMr) { $taskArgs += " -CreateMr" }
$action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument $taskArgs -WorkingDirectory $repo
$trigger = New-ScheduledTaskTrigger -Daily -At $At
# -WakeToRun: 절전 중이면 깨워서 돈다(Windows 전원 설정상 충전기를 꽂았을 때만 깨움). 도는 동안 절전 막기는 motion_improve.py(keep_awake).
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Hours 3)
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Force `
    -Description "noddsay 모션 인식 자동 개선 밤 작업(scripts/motion-improve). 기록: Logs/motion-improve/nightly.log" | Out-Null
Write-Output "등록했어요: $TaskName (매일 $At, python: $python, MR 만들기: $([bool]$CreateMr))"
