# Local build (Windows PowerShell)

Requirements: .NET SDK 11.0.100 and your own official Meitou 0.53.0 DLL directory containing Meitou.Core.dll, Meitou.Data.dll, Meitou.Simulation.dll and MeitouClient.dll. These files are not included. No proprietary game data or binary is vendored.

From the repository root, with the path pointing to your existing official Meitou installation:

```powershell
$refs = 'C:\path\to\official\Meitou-0.27.0'
dotnet build Sources/RescueServices/RescueServices.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
dotnet build Sources/PureChecks/PureChecks.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
dotnet ./out/bin/PureChecks/release/PureChecks.dll
dotnet build Sources/Packager/Packager.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
if (Test-Path -LiteralPath './out/stage') { throw 'Use an empty staging directory; a second Copy-Item would nest the module.' }
Copy-Item -LiteralPath './mod/Rescue Services' -Destination ./out/stage -Recurse
dotnet ./out/bin/Packager/release/Packager.dll ./out/stage
Copy-Item -LiteralPath ./out/bin/RescueServices/release/RescueServices.Meitou.dll -Destination ./out/stage
```

The `Verification` project is retained as historical integration source from Meitou 0.25, not a current runtime certification. It may expect legacy settings, labels and fixtures. Modern game tests are still required; install neither of two versions together and use a disposable save. This source snapshot is a 0.53 candidate, not an assertion of game compatibility.

No third-party code or Meitou/Kenshi binaries are distributed. No license grant is claimed by this candidate snapshot.
## Optional managed harness

Use the complete official managed runtime and your own stock Kenshi data. No graphical client, GPU or real save is loaded; the fixture uses synthetic characters and engine open-ground movement.

```powershell
$env:MEITOU_DATA_DIR = Join-Path (Get-Location) 'out/isolated-data'
dotnet build Sources/ManagedVerification/Verification.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
dotnet ./out/bin/Verification/release/Verification.dll $refs verify 'C:\path\to\Kenshi' './out/stage' en_GB
```

Repeat with `fr_FR`. This does not certify actual navigation on stock map.
## Meitou 0.27 compatibility candidate 0.2.1
Version distincte : cible exacte 0.27.0/API 2. Compilation et tests synthétiques sur les DLL exactes installées : 20/20 EN et 20/20 FR (native NPC first aid; `PlayerState.Owns` absent en 0.27: garde cible joueur/faction équivalente, paiement/équipement/soin/anti-doublon). Aucun jeu graphique, GPU ni sauvegarde utilisateur. La version 0.53 historique reste distincte.
