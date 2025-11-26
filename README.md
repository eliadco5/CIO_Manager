# CIO Manager Service

A .NET 8 Windows Service for managing Check In/Out payment processing, migrated from PowerBuilder.

## Overview

This service monitors a Sybase database for pending payment requests and spawns external processes to handle them. It replaces the legacy PowerBuilder `checkinout_mngr` application.

## Features

- **Concurrent processing** with configurable limits (default: 3)
- **Process monitoring** with timeout and automatic cleanup
- **Retry logic** with configurable max attempts
- **Structured logging** with daily rolling files
- **Health checks** infrastructure (ready for monitoring integration)
- **Graceful shutdown** - waits for running processes to complete

## Project Structure

```
src/CioManager.Service/
├── Configuration/          # Settings classes (strongly-typed config)
├── Data/                   # Repository pattern for DB access
├── Extensions/             # DI and host builder extensions
├── Health/                 # Health check implementations
├── Models/                 # Domain models
├── Services/
│   ├── Execution/          # Payment executors (External/Internal/Mock)
│   ├── Processing/         # Main processing orchestrator
│   └── Tracking/           # Process lifecycle tracking
└── Workers/                # Background worker service
```

## Requirements

- .NET 8 SDK (for building)
- .NET 8 Runtime (for running)
- Sybase ODBC Driver configured on target machine
- Windows OS (Windows Service)

## Configuration

### appsettings.json

```json
{
  "Database": {
    "ConnectionString": "DSN=fattal_maindb",
    "CommandTimeoutSeconds": 30,
    "RetryCount": 3,
    "RetryDelayMs": 1000
  },
  "Processing": {
    "MaxConcurrentProcesses": 3,
    "PollingIntervalSeconds": 5,
    "ProcessTimeoutMinutes": 30,
    "StaleProcessCleanupOnStartup": true,
    "ExecutablePath": "C:\\path\\to\\checkinout.exe",
    "ExecutionMode": "External",
    "UseMocks": false
  },
  "Retry": {
    "MaxAttempts": 3,
    "DelayBetweenAttemptsMs": 5000,
    "MarkFailedAfterMaxAttempts": true
  },
  "Logging": {
    "Directory": "logs",
    "FileNamePattern": "cio_manager_.log",
    "RetainDays": 30,
    "MinimumLevel": "Information"
  }
}
```

### Configuration Options

| Section | Setting | Description | Default |
|---------|---------|-------------|---------|
| Database | ConnectionString | ODBC connection string or DSN | - |
| Database | CommandTimeoutSeconds | SQL command timeout | 30 |
| Database | RetryCount | DB operation retry attempts | 3 |
| Processing | MaxConcurrentProcesses | Max parallel processes | 3 |
| Processing | PollingIntervalSeconds | DB polling frequency | 5 |
| Processing | ProcessTimeoutMinutes | Kill process after timeout | 30 |
| Processing | ExecutablePath | Path to checkinout.exe | - |
| Processing | ExecutionMode | External/Internal/Mock | External |
| Retry | MaxAttempts | Max retries per request | 3 |
| Retry | MarkFailedAfterMaxAttempts | Mark as failed (-1) after max | true |
| Logging | MinimumLevel | Debug/Information/Warning/Error | Information |

## Build

```bash
# Debug build
dotnet build

# Release build
dotnet publish -c Release -o ./publish
```

## Development

### Run as Console

```bash
cd src/CioManager.Service
dotnet run
```

### Run with Test Mode (Mock DB & Executor)

```bash
DOTNET_ENVIRONMENT=Testing dotnet run
```

### Run Process Kill Test

```bash
cd src/CioManager.Service/bin/Debug/net8.0
DOTNET_ENVIRONMENT=ProcessKillTest ./CioManager.Service.exe
```

## Testing Modes

| Mode | Config File | Description |
|------|-------------|-------------|
| Default | appsettings.json | Production mode with real DB |
| Development | appsettings.Development.json | Dev settings |
| Testing | appsettings.Testing.json | Mock DB + Mock executor |
| ProcessKillTest | appsettings.ProcessKillTest.json | Mock DB + real process spawning |

## Database Schema

**Table:** `checkinout_payments`

| Column | Type | Description |
|--------|------|-------------|
| c_serial | BIGINT (PK) | Payment serial number |
| c_result | INT | 0=pending, >0=success, -1=failed |
| c_process_id | BIGINT | Process ID when running |

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                      PaymentWorker                               │
│                   (BackgroundService)                            │
│                    Timer: 5 seconds                              │
└─────────────────────┬───────────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────────┐
│                    PaymentProcessor                              │
│              (Orchestrates processing)                           │
│         SemaphoreSlim: MaxConcurrentProcesses                    │
└──────────┬─────────────────────────────────┬────────────────────┘
           │                                 │
           ▼                                 ▼
┌─────────────────────┐           ┌─────────────────────┐
│  PaymentRepository  │           │   PaymentExecutor   │
│   (Sybase/Mock)     │           │ (External/Internal) │
└─────────────────────┘           └──────────┬──────────┘
                                             │
                                             ▼
                                  ┌─────────────────────┐
                                  │   ProcessTracker    │
                                  │  (Monitor PIDs)     │
                                  └─────────────────────┘
```

## Logging

Logs are written to:
- **Console** (when running interactively)
- **File**: `logs/cio_manager_YYYYMMDD.log` (rolling daily)

Log format:
```
2025-11-26 18:26:46.729 +02:00 [INF] Processing serial 1001
2025-11-26 18:26:51.771 +02:00 [WRN] Process timed out for serial 1001. Killing PID 6856...
```

## Error Handling

| Scenario | Behavior |
|----------|----------|
| DB connection failure | Retry with exponential backoff |
| Process timeout | Kill process, increment retry count |
| Max retries exceeded | Mark request as failed (c_result = -1) |
| Service shutdown | Wait 30s for processes, then terminate |

## Windows Service Installation

See [OPERATIONS.md](OPERATIONS.md) for deployment instructions.

## Migration from PowerBuilder

| PB Component | .NET Equivalent |
|--------------|-----------------|
| nvo_manager | PaymentProcessor + PaymentWorker |
| d_checkinout_payments | PaymentRepository |
| n_processes | ProcessTracker |
| f_write_log | Serilog |
| checkinout_mngr.ini | appsettings.json |

## License

Proprietary - Internal Use Only
