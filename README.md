# ❄ SnowSweep — Smart PC Cleaner (Christmas Edition)

![SnowSweep — know what fills your disk and free it up safely](docs/preview.png)

### ⬇ [Download SnowSweep v1.1 (Windows 10 / 11)](https://github.com/m7ak/snowsweep/raw/snowsweep-v1/release/SnowSweep-v1.1.zip)

SnowSweep shows exactly what takes up your disk space, **explains what every big folder and file is**, tells you whether Windows needs it or it's junk, and removes everything that is 100% safe with one click.

English by default. Press the **EN / RO** button in the title bar to switch to Romanian.

## How to start
1. Unzip `SnowSweep-v1.1.zip` anywhere (for example on the Desktop).
2. Double-click **SnowSweep.exe** and accept the administrator prompt. Admin rights are needed to clean system files and RAM.
3. If you see "Windows protected your PC" (SmartScreen), click **More info → Run anyway**. It appears because the app isn't digitally signed.

Nothing to install. It uses .NET Framework 4.8, which is already part of Windows 10/11.

## What it does
| Section | What it does |
|---|---|
| **Home** | Overview: disk, RAM, how many GB of junk can be safely removed, all drives, and a Christmas countdown |
| **Disk space** | Lists folders and files **from biggest to smallest**. Every item gets a label (**SAFE TO DELETE**, **YOUR CHOICE**, **PROGRAM**, **YOUR FILES**, **WINDOWS · KEEP**) and a plain-words explanation. Click ⓘ on any row to learn what it is and what to do with it. After each scan, a banner shows **how many GB can be freed safely**, and **Review & clean** removes them |
| **Smart Clean** | One-click **Clean everything safe**: temp files, Recycle Bin, browser and app caches, Windows Update leftovers, old driver installers, crash dumps, logs, Steam leftovers, developer caches. Optional items with a short explanation of the trade-off: `Windows.old`, hibernation file, Windows update cleanup (DISM), old installers in Downloads, GPU shader cache |
| **Memory** | Live chart, free RAM in one click, and the programs using the most memory |
| **Programs** | All installed programs sorted by size, with search and uninstall |
| **Startup apps** | Turn programs that start with Windows on or off |
| **Organize files** | Sorts Downloads or Desktop into folders (Images, Videos, Documents, Archives, Installers…) with Undo |

### "Why is Program Files 200 GB?"
Open it in **Disk space**. Each subfolder is matched with the installed program it belongs to, with name, publisher and size, plus an **Uninstall** button. Folders that no longer belong to any installed program are marked **Not linked to an installed program**, so you can spot leftovers from apps you already removed. Steam, Epic, EA and other game folders are recognized too.

## Safety
- Windows, `System32`, `WinSxS`, `pagefile.sys`, the drive root, your user folders and `ProgramData` **can't be deleted** from the app.
- "Clean everything safe" only touches items marked **SAFE TO DELETE**: things that Windows and apps rebuild automatically.
- **YOUR CHOICE** items are never selected automatically. Each one explains what you would lose.
- Installed programs are removed with their own uninstaller, never by deleting the folder.
- Passwords, browser history, cookies and documents are never touched. Files in use are skipped.

Error log: `%AppData%\SnowSweep\log.txt`

## Build from source (optional)
You need the .NET SDK 8 or newer:
```
cd src
dotnet build -c Release
```
Output: `src\bin\Release\net48\SnowSweep.exe`

---

### 🇷🇴 Pe scurt, în română
SnowSweep îți arată ce ocupă spațiu pe disk și **îți explică ce este fiecare folder și fișier**: dacă Windows are nevoie de el, dacă e un program instalat sau dacă e junk. Cu un click șterge tot ce e 100% sigur. Apasă **EN / RO** în bara de titlu ca să treci programul în română.
