# WashFlow

[Try the interactive demo on Netlify](https://washflow051.netlify.app/)

The Netlify demo uses fictional bookings saved in this browser only. It simulates the staff workflow and receipts without making real reservations. The full ASP.NET Core app below runs separately with SQL Server. Netlify builds the public demo from the homepage, package catalogue and static assets with `node demo/build.mjs` and publishes only `dist/`.

A single-site car wash booking and operations app for Bloemfontein, South Africa. Built with C#, ASP.NET Core MVC, Bootstrap 5, Identity and Entity Framework Core. Windows uses SQL Server Express LocalDB by default.

![WashFlow booking homepage with a blue coupe in the wash bay](docs/home.png)

## Run in Visual Studio

1. Install **Visual Studio 2026** with **ASP.NET and web development**, the **.NET 10 SDK** and **SQL Server Express LocalDB**. LocalDB is available under Individual components in Visual Studio Installer.
2. Choose **Clone a repository** and paste `https://github.com/Mohau051/washflow.git`.
3. Open **WashFlow.sln**. Set **WashFlow** as the startup project, wait for NuGet restore, select the **http** launch profile and press **Ctrl+F5**.
4. Open [localhost:5247](http://localhost:5247). On first launch, the app creates the WashFlow database on `(localdb)\MSSQLLocalDB`, creates Identity roles and adds six wash packages. No accounts, bookings or payments are preloaded.
5. Choose **Sign in → Set up the business owner** on the development computer. Pick your own email and password. Setup is available only in Development over loopback until an owner exists. Use a separate browser profile or private window for your customer account.

Use **View → SQL Server Object Explorer** to inspect the database. The http profile is for local development only. The https profile also supports `https://localhost:7032` with a trusted development certificate.

## Try one complete wash

1. As a customer, open **Book a wash**, select Full House, and choose an available time. Register or sign in, add a car and contact number, and confirm. Select **Save or update this vehicle** to reuse it later in **My bookings → My vehicles**.
2. Reschedule or cancel before check-in. Customers can see only their own booking records. Changes to saved vehicles leave historical bookings untouched.
3. As the owner, select the booking date in **Staff desk**. Check-in is available on that date. Advance through washing, drying, quality check and ready for collection. The customer page checks for changes every eight seconds and displays a collection notice.
4. Record the actual on-site payment by cash, card or EFT before marking the vehicle collected. **Receipt** opens a printable copy you can save as a PDF. No money moves through the app.
5. Open **Finance** to record an expense and compare daily or monthly payments and expenses. Net receipts are payments received less recorded expenses for the period. These reports cover cash flow only.
6. In **Management**, adjust package prices and durations or set supply counts and low-stock thresholds. To add staff, ask them to register as customers first. The owner assigns their role by email. They then sign in again.

| Account | Access |
| --- | --- |
| Customer | Own bookings, saved vehicles, progress and receipts |
| Employee | View schedule and advance assigned washes |
| Receptionist | Handle walk-ins, bookings, assignments, queue and payments |
| Manager | Reception plus inventory, pricing and finance |
| Owner | Manager permissions plus staff access control |

## Scheduling and pricing

Three bays operate daily from 08:00 to 18:00 South African time. Bookings open 30 days ahead in 15-minute start intervals. Walk-ins use the next available scheduled slot. Each reservation occupies five-minute blocks for the full wash duration. Unique database indexes prevent double booking a bay or registration. Rescheduling runs in a transaction and restores the old reservation on conflict. Only one car can be in active service per bay.

| Package | Time | Starting price |
| --- | ---: | ---: |
| Exterior Wash | 20 min | R70 |
| Full House | 45 min | R150 |
| Wash & Polish | 60 min | R250 |
| Interior Cleaning | 25 min | R80 |
| Engine Cleaning | 30 min | R120 |
| Premium Valet | 120 min | R650 |

Confirmed bookings keep their price and duration. Rescheduling uses the current menu. Service animations and the water spray respect reduced-motion preferences.

## Development and tests

From the repository root with .NET 10 installed.

```sh
dotnet restore
dotnet test -c Release
dotnet run --project WashFlow --launch-profile http
```

Tests run against isolated in-memory SQLite databases and also inspect the SQL Server create script. On macOS and Linux the app defaults to a local SQLite file. To select a provider explicitly set `DatabaseProvider` to `SqlServer` or `Sqlite`. For a dedicated SQL Server database, override `ConnectionStrings__SqlServer` using environment variables or user secrets. Never commit credentials. Providers store independent data.

This first release uses EnsureCreated for a new, empty database. Back up records before schema changes and plan migrations before production use. Keep Development and owner setup on your own computer. Before public deployment configure HTTPS, trusted hosts, production account provisioning and recovery, persistent data-protection keys, monitoring and backups.

## Assets

Bootstrap, Bootstrap Icons and Plus Jakarta Sans are bundled locally with their licenses in `WashFlow/wwwroot`. The hero image is AI-generated.
