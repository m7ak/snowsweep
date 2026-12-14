# ❄ SnowSweep — PC Cleaner (Ediția de Crăciun)

![SnowSweep — află ce îți ocupă disk-ul și curăță totul](docs/prezentare.png)

### ⬇ [Descarcă SnowSweep v1.0 (Windows 10 / 11)](https://github.com/m7ak/snowsweep/raw/snowsweep-v1/release/SnowSweep-v1.0.zip)

Program pentru Windows 10 / 11 care îți arată exact ce îți ocupă spațiul și te ajută să faci curat.

## Cum îl pornești
1. Dezarhivează `SnowSweep-v1.0.zip` oriunde (de ex. pe Desktop).
2. Dublu-click pe **SnowSweep.exe** → acceptă cererea de administrator (e necesară pentru curățarea fișierelor de sistem și a RAM-ului).
3. Dacă apare „Windows a protejat PC-ul" (SmartScreen): **Mai multe informații → Rulează oricum**. Apare pentru că programul nu e semnat digital.

Nu trebuie instalat nimic: folosește .NET Framework 4.8, care e deja în Windows 10/11.

## Ce face
| Secțiune | Ce face |
|---|---|
| **Acasă** | Rezumat: disk, RAM, câte GB de fișiere inutile ai, toate unitățile, numărătoare inversă până la Crăciun |
| **Spațiu pe disk** | Scanează o unitate sau un folder și listează folderele/fișierele **de la cel mai mare la cel mai mic**. Click pe un folder ca să intri în el. Tab separat cu **Top 250 cele mai mari fișiere**. Ștergere în Coș sau definitivă |
| **Curățare junk** | Temp, Coș de reciclare, cache browsere (Chrome, Edge, Firefox, Brave, Opera, Vivaldi), cache aplicații (Discord, Spotify, Steam, Teams, Slack, VS Code), Windows Update, Delivery Optimization, crash dumps, loguri, shader cache GPU, miniaturi |
| **Memorie RAM** | Grafic live, eliberare RAM (working set + memorie standby), programele care consumă cel mai mult cu buton de închidere |
| **Programe** | Toate programele instalate, ordonate după mărime, cu căutare și dezinstalare |
| **Pornire Windows** | Activezi/dezactivezi programele care pornesc cu Windows (la fel ca în Task Manager) |
| **Organizează fișiere** | Sortează automat Descărcări/Desktop în foldere: Imagini, Video, Muzică, Documente, Arhive, Instalatori… (cu Anulează) |

Butonul ❄ din colțul de sus pornește/oprește ninsoarea.

## Siguranță
- Folderul Windows, rădăcina discului, `pagefile.sys` etc. **nu pot fi șterse** din aplicație.
- Pentru `hiberfil.sys` ți se oferă dezactivarea hibernării (`powercfg -h off`).
- La Program Files / AppData primești un avertisment înainte de ștergere.
- Curățarea junk nu atinge parole, istoric, cookie-uri sau documente.
- Fișierele folosite de alte programe sunt sărite automat.

Jurnal de erori: `%AppData%\SnowSweep\log.txt`

## Compilare din sursă (opțional)
Ai nevoie de .NET SDK 8 sau mai nou:
```
cd src
dotnet build -c Release
```
Rezultatul: `src\bin\Release\net48\SnowSweep.exe`
