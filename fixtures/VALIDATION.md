# Verification summary

Production and pure checks compiled against unmodified official Meitou 0.53.0 assemblies using .NET SDK 11.0.100 (zero warnings/errors). 8 pure tests: bounded pricing and balance validation. Native dispatch acceptance, cooldown and path traversal still require game verification.

These checks do not start a graphical client, a game session, or load a real save. Do not equate compile or pure checks with actual game compatibility. No logs, game data, saved state or private paths are published.

Managed integration: 20 checks each en_GB and fr_FR, official managed 0.53 engine, stock data read-only, synthetic characters and open ground. Native loader, localized quote, no-funds refusal, duplicate requests rejected, one accepted fee of 25, native NPC movement and treatment, native equipped Hundred Guardian treats unconscious player fixture. No GUI, real terrain navigation, actual save or GPU.

2026-12-28: Independent source-only rebuild: 4 clean builds, 8 pure tests, and all 20 EN managed checks repeated after packaging; no real client or player save. Repeated staging was reproduced nesting a second module directory, hence the build guard.

## 0.2.1 local Meitou 0.27
Exact installed managed runtime 0.27.0/API 2, production and test builds zero errors/warnings, 20/20 native managed checks each en_GB and fr_FR. native NPC first aid; `PlayerState.Owns` absent en 0.27: garde cible joueur/faction équivalente, paiement/équipement/soin/anti-doublon. Historical 0.53 build remains unchanged. No live gameplay, real saves, GUI or GPU.
## 0.2.2 native 0.27.0
Three reproduced dispatch-state symptoms fixed by excluding Dormant patients and responders. 30/30 native fixture assertions each EN and FR, 8/8 pure fee checks; no mechanics, fee or cooldown change. See AUDIT-0.2.2.md. No live game or real save.
