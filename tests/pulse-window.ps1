$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$null = [System.Windows.Application]::new()
[System.Windows.Application]::Current.ShutdownMode = 'OnExplicitShutdown'
[System.Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path dist/Helix.exe).Path)
$type = $assembly.GetType('Helix.Desktop.Services.HelixAppController',$true)
$app = [Activator]::CreateInstance($type)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
function Invoke-PulseMethod([string]$name) { $type.GetMethod($name,$flags).Invoke($app,$null) }
function Read-PulseField([string]$name) { $type.GetField($name,$flags).GetValue($app) }
function Write-PulseField([string]$name,$value) { $type.GetField($name,$flags).SetValue($app,$value) }
try {
  $app.State.Config.AnimationsEnabled = $false
  Write-PulseField kind 'split'
  Write-PulseField hint 'Compare these two windows?'
  Invoke-PulseMethod ShowPulseCard
  $card = Read-PulseField card
  $card.UpdateLayout()
  if (!$card.IsVisible -or $card.ActualHeight -lt 90) {throw 'Native card not visible'}
  Invoke-PulseMethod FoldCard
  if (!(Read-PulseField folded)) {throw 'Fold failed'}
  Invoke-PulseMethod FoldCard
  Invoke-PulseMethod DismissOffer
  if ((Read-PulseField card) -or $app.State.Config.PulseSkips['split'] -ne 1){throw 'Reject failed'}
  $batch = [Collections.Generic.List[string]]::new()
  $batch.Add('test-placeholder')
  Write-PulseField pendingBatch $batch
  Invoke-PulseMethod ShowPulseCard
  Invoke-PulseMethod RunBatch
  Invoke-PulseMethod PauseBatch
  $frame = [Windows.Threading.DispatcherFrame]::new()
  $timer = [Windows.Threading.DispatcherTimer]::new()
  $timer.Interval = [TimeSpan]::FromMilliseconds(1300)
  $timer.add_Tick({$frame.Continue=$false})
  $timer.Start()
  [Windows.Threading.Dispatcher]::PushFrame($frame)
  $timer.Stop()
  if (!(Read-PulseField paused) -or !(Read-PulseField queued) -or (Read-PulseField steps)) {throw 'Action continued during pause'}
  Invoke-PulseMethod PauseBatch
  Invoke-PulseMethod StopBatch
  if ((Read-PulseField queued) -or (Read-PulseField paused)){throw 'Stop failed'}
  Write-Output 'Pulse WPF smoke PASS'
} finally { $app.Dispose() }
