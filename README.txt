SCADA aplikacija - uputstvo za pokretanje (Visual Studio 2026)
================================================================

1) Otvoriti PSUSUproject.sln u Visual Studio 2026.

2) Restore NuGet paketa:
   Desni klik na Solution -> Restore NuGet Packages
   (ili Build -> Restore NuGet Packages ako se ne pokrene automatski)

3) Konekcija ka bazi:
   U fajlovima ScadaGUI/App.config i DataConcentrator/App.config nalazi se:

   <connectionStrings>
     <add name="ScadaContext"
          connectionString="Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=ScadaDb;Integrated Security=True;MultipleActiveResultSets=True"
          providerName="System.Data.SqlClient"/>
   </connectionStrings>

   Ako ne koristite LocalDB nego "pravi" SQL Server (npr. lokalnu instalaciju
   ili SQL Server Express), promenite "Data Source" u oba App.config fajla,
   npr:  Data Source=localhost\SQLEXPRESS;...

   Baza "ScadaDb" i sve tri (+ jedna dodatna) tabele se kreiraju automatski
   pri prvom pokretanju aplikacije (Entity Framework Code First).

4) Postaviti ScadaGUI kao Startup Project (desni klik -> Set as Startup Project),
   zatim pokrenuti (F5).

Struktura resenja
------------------
- PLCSimulator      -> simulira 4 AI, 4 AO, 4 DI, 4 DO adrese (ADDR001-ADDR016)
- DataConcentrator  -> model tagova/alarma, EF Code First kontekst, skeniranje,
                       provera alarma, generisanje izvestaja, logovanje, export/import
- ScadaGUI          -> WPF interfejs (MainWindow, AddWindow, AlarmDetailsWindow, FilterWindow)

Dodatne funkcionalnosti implementirane u ovom resenju
------------------------------------------------------
4) Filtriranje podataka  - dugme "Filter" u MainWindow-u otvara FilterWindow
                           (ime taga / vreme od-do / vrednost od-do, sva polja opciona,
                           dugme "Generate TXT").
7) Trace bitovi za logove - checkbox-ovi u MainWindow-u (Tag add/remove, Alarms, Write,
                           Scan on/off, Report/Filter, Import/Export, Error) definisu
                           koje se kategorije upisuju u system.log; trenutni "traceword"
                           (numericka vrednost bitmaske) se prikazuje pored checkbox-ova.
6) Export/import konfiguracije - dugmad "Export config" / "Import config", cuva/ucitava
                           sve tagove u JSON formatu (System.Runtime.Serialization.Json,
                           ne zahteva dodatne NuGet pakete).

system.log se generise u folderu gde se nalazi ScadaGUI.exe (bin\Debug ili bin\Release).

Napomena
--------
Ovo je resenje generisano na osnovu vaseg skeleta - struktura projekata, namespace-ovi
i vec postojeci fajlovi (Tag.cs, ContextClass.cs, PLC.cs, MainWindow skelet) su ocuvani,
a nedostajuci delovi (TODO komentari, prazne klase) su dopunjeni. U PLCSimulatorManager.cs
su dopunjene nedostajuce adrese (bile su koriscene u kodu, ali nikad dodate u recnik -
izazivalo bi gresku pri pokretanju) i dodato je zakljucavanje (lock) na Get/Set metode,
sto zadatak eksplicitno trazi.
