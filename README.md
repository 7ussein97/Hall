# Hall Booking System

A web-based hall booking management system built with ASP.NET Core MVC and Entity Framework Core.

## Features

### User Roles
- **Admin** - Manage users, halls, and view all bookings
- **Consumer** - Hall owners who can list and manage their halls
- **Customer** - Users who can browse and book halls

### Core Functionality
- 🏛️ **Hall Management** - Create, edit, and manage hall listings with images
- 📅 **Booking System** - Book halls with date/time selection
- 👥 **User Management** - Role-based access control
- 🔐 **Authentication** - Secure cookie-based authentication
- 📍 **Location Support** - Google Maps integration for hall locations

## Tech Stack

- **Framework:** ASP.NET Core 8.0 MVC
- **Database:** SQL Server with Entity Framework Core
- **Authentication:** Cookie Authentication
- **Frontend:** Bootstrap 5, jQuery

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (Express or higher)

## Getting Started

### 1. Clone the repository
```bash
git clone git@github.com:7ussein97/Hall.git
cd Hall
```

### 2. Configure the database connection
Update the connection string in `Hall/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=YOUR_SERVER;Database=HallBooking;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

### 3. Apply database migrations
```bash
cd Hall
dotnet ef database update
```

### 4. Run the application
```bash
dotnet run
```

The application will be available at `https://localhost:5001` or `http://localhost:5000`

## Project Structure

```
Hall/
├── Context/           # Database context
├── Controllers/       # MVC controllers
├── Dto/              # Data transfer objects
├── Helper/           # Utility classes
├── Migrations/       # EF Core migrations
├── Models/           # Entity models
├── Views/            # Razor views
│   ├── Admin/        # Admin dashboard views
│   ├── Booking/      # Booking management views
│   ├── Consumer/     # Hall owner views
│   ├── Hall/         # Public hall views
│   ├── Home/         # Homepage views
│   ├── Login/        # Authentication views
│   └── Shared/       # Layout and shared partials
└── wwwroot/          # Static files (CSS, JS, images)
```

## Models

### Hall
- Name, Description, Location
- Price per hour, Capacity
- Google Maps URL support
- Multiple images support

### Booking
- Start/End date selection
- Status tracking (Pending, Confirmed, Cancelled, Completed)

### User
- Civil number, Name, Email
- Role-based access (admin, consumer, customer)

## License

This project is for educational purposes.
