# CIO Manager Service - Operations Guide

This guide is for IT/Operations teams deploying and managing the CIO Manager Service.

---

## Table of Contents

1. [Prerequisites](#prerequisites)
2. [Installation](#installation)
3. [Configuration](#configuration)
4. [Service Management](#service-management)
5. [Monitoring](#monitoring)
6. [Troubleshooting](#troubleshooting)
7. [Maintenance](#maintenance)

---

## Prerequisites

### System Requirements

- **OS:** Windows Server 2016 or later / Windows 10 or later
- **Runtime:** .NET 8 Runtime ([Download](https://dotnet.microsoft.com/download/dotnet/8.0))
- **Database:** Sybase ODBC Driver configured
- **Disk Space:** ~50 MB for application + space for logs

### Verify .NET Runtime

```cmd
dotnet --list-runtimes
```

Should show: `Microsoft.NETCore.App 8.x.x`

If not installed, download from: https://dotnet.microsoft.com/download/dotnet/8.0

---

## Installation

### Option A: Quick Install (Using Batch Files)

The deployment package includes batch files for easy installation.

#### Step 1: Copy Package

Copy the entire `CioManager` folder to the target server:

```
C:\Services\CioManager\
├── CioManager.Service.exe
├── appsettings.json          ← CONFIGURE THIS FIRST
├── install.bat               ← Run as Administrator
├── uninstall.bat
├── start.bat
├── stop.bat
├── status.bat
├── README.md
├── *.dll (dependencies)
└── logs\                     ← Created automatically
```

#### Step 2: Configure

Edit `appsettings.json` with your settings:
- Set `Database.ConnectionString` to your Sybase connection
- Set `Processing.ExecutablePath` to your checkinout.exe path

#### Step 3: Install

Right-click `install.bat` → **Run as Administrator**

#### Step 4: Start

Run `start.bat` (as Administrator) or use `services.msc`

#### Step 5: Verify

Run `status.bat` to check service status and view recent logs.

#### Batch Files Reference

| File | Purpose |
|------|---------|
| `install.bat` | Install and configure Windows Service (Run as Admin) |
| `uninstall.bat` | Stop and remove the service |
| `start.bat` | Start the service |
| `stop.bat` | Stop the service |
| `status.bat` | Show service status and recent log entries |

---

### Option B: Manual Install (Using sc.exe)

#### Step 1: Create Installation Directory

```cmd
mkdir C:\Services\CioManager
```

#### Step 2: Copy Files

Copy the published files to the installation directory:

```
C:\Services\CioManager\
├── CioManager.Service.exe
├── CioManager.Service.dll
├── appsettings.json          ← CONFIGURE THIS
├── *.dll (dependencies)
└── logs\                     ← Created automatically
```

#### Step 3: Configure the Service

Edit `appsettings.json` - see [Configuration](#configuration) section.

#### Step 4: Install Windows Service

Open **Command Prompt as Administrator**:

```cmd
sc create "CIO Manager" binPath="C:\Services\CioManager\CioManager.Service.exe" start=auto DisplayName="CIO Manager Payment Service"
```

#### Step 5: Configure Service Recovery

```cmd
sc failure "CIO Manager" reset=86400 actions=restart/60000/restart/60000/restart/60000
```

This configures automatic restart on failure (after 60 seconds, up to 3 times per day).

#### Step 6: Start the Service

```cmd
sc start "CIO Manager"
```

---

## Configuration

### Configuration File Location

```
C:\Services\CioManager\appsettings.json
```

### Minimal Required Configuration

```json
{
  "Database": {
    "ConnectionString": "Driver={Adaptive Server Enterprise};Server=your_server;Port=5000;Database=XXX_maindb;UID=your_user;PWD=your_password;"
  },
  "Processing": {
    "ExecutablePath": "C:\\path\\to\\checkinout.exe"
  }
}
```

### Full Configuration Reference

```json
{
  "Database": {
    "ConnectionString": "Driver={Adaptive Server Enterprise};Server=your_server;Port=5000;Database=XXX_maindb;UID=your_user;PWD=your_password;",
    "CommandTimeoutSeconds": 30,
    "RetryCount": 3,
    "RetryDelayMs": 1000
  },
  "Processing": {
    "MaxConcurrentProcesses": 3,
    "PollingIntervalSeconds": 5,
    "ProcessTimeoutMinutes": 30,
    "StaleProcessCleanupOnStartup": true,
    "ExecutablePath": "C:\\Projects22\\PBExtraApp\\Checkinout\\checkinout.exe",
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

### Configuration Parameters

| Parameter | Description | Recommended Value |
|-----------|-------------|-------------------|
| `Database.ConnectionString` | ODBC DSN or full connection string | Your Sybase DSN |
| `Processing.MaxConcurrentProcesses` | How many payments to process simultaneously | 3-5 |
| `Processing.PollingIntervalSeconds` | How often to check for new payments | 5 |
| `Processing.ProcessTimeoutMinutes` | Kill stuck processes after this time | 30 |
| `Processing.ExecutablePath` | Full path to checkinout.exe | Customer-specific |
| `Retry.MaxAttempts` | Retry failed payments this many times | 3 |
| `Logging.MinimumLevel` | Log verbosity: Debug, Information, Warning, Error | Information |
| `Logging.RetainDays` | Delete logs older than this | 30 |

### Applying Configuration Changes

After editing `appsettings.json`:

```cmd
sc stop "CIO Manager"
sc start "CIO Manager"
```

---

## Service Management

### Start Service

```cmd
sc start "CIO Manager"
```

Or via Services GUI: `services.msc`

### Stop Service

```cmd
sc stop "CIO Manager"
```

### Check Status

```cmd
sc query "CIO Manager"
```

### View Service in Event Viewer

1. Open Event Viewer (`eventvwr.msc`)
2. Navigate to: Windows Logs → Application
3. Filter by Source: "CIO Manager"

### Uninstall Service

```cmd
sc stop "CIO Manager"
sc delete "CIO Manager"
```

---

## Monitoring

### Log Files

**Location:** `C:\Services\CioManager\logs\`

**File Pattern:** `cio_manager_YYYYMMDD.log`

### Reading Logs

```cmd
# View today's log
type C:\Services\CioManager\logs\cio_manager_20251126.log

# Follow log in real-time (PowerShell)
Get-Content C:\Services\CioManager\logs\cio_manager_*.log -Wait -Tail 50
```

### Log Levels

| Level | Meaning |
|-------|---------|
| `[DBG]` | Debug - detailed diagnostic info |
| `[INF]` | Information - normal operations |
| `[WRN]` | Warning - potential issues |
| `[ERR]` | Error - failures requiring attention |

### Key Log Messages

| Message | Meaning |
|---------|---------|
| `Payment Worker started` | Service started successfully |
| `Processing serial XXXX` | Started processing a payment |
| `Serial XXXX processed successfully` | Payment completed |
| `Process timed out for serial XXXX` | Process killed due to timeout |
| `Serial XXXX exceeded max retry attempts` | Payment marked as failed |
| `Cannot connect to database` | Database connection issue |

### Health Indicators

**Healthy Service:**
```
[INF] Found 3 pending requests. Available slots: 3
[INF] Processing serial 1001
[INF] Serial 1001 processed successfully. Duration: "00:00:02.5"
```

**Problem Indicators:**
```
[ERR] Cannot connect to database
[WRN] Process timed out for serial 1001
[WRN] Serial 1001 exceeded max retry attempts
```

---

## Troubleshooting

### Service Won't Start

1. **Check .NET Runtime:**
   ```cmd
   dotnet --list-runtimes
   ```

2. **Check Event Viewer** for errors

3. **Run manually to see errors:**
   ```cmd
   cd C:\Services\CioManager
   CioManager.Service.exe
   ```

### Database Connection Errors

1. **Verify ODBC DSN:**
   - Open ODBC Data Sources (64-bit)
   - Test the DSN connection

2. **Check connection string** in `appsettings.json`

3. **Check logs** for specific error message

### Processes Not Running

1. **Verify ExecutablePath** exists:
   ```cmd
   dir "C:\path\to\checkinout.exe"
   ```

2. **Check if checkinout.exe works manually:**
   ```cmd
   "C:\path\to\checkinout.exe" 12345
   ```

3. **Check MaxConcurrentProcesses** setting

### High CPU/Memory

1. **Check MaxConcurrentProcesses** - reduce if needed

2. **Check for stuck processes:**
   ```cmd
   tasklist | findstr checkinout
   ```

3. **Check ProcessTimeoutMinutes** setting

### Logs Not Created

1. **Check Logging.Directory** path exists

2. **Verify service has write permissions**

3. **Check disk space**

---

## Maintenance

### Log Cleanup

Logs are automatically cleaned based on `Logging.RetainDays` setting.

Manual cleanup:
```cmd
forfiles /p "C:\Services\CioManager\logs" /s /m *.log /d -30 /c "cmd /c del @path"
```

### Backup Configuration

Before updates, backup:
```cmd
copy C:\Services\CioManager\appsettings.json C:\Backups\appsettings.json.bak
```

### Updating the Service

1. Stop the service:
   ```cmd
   sc stop "CIO Manager"
   ```

2. Backup current installation

3. Copy new files (preserve `appsettings.json`)

4. Start the service:
   ```cmd
   sc start "CIO Manager"
   ```

5. Verify in logs

### Performance Tuning

| Symptom | Adjustment |
|---------|------------|
| Queue building up | Increase `MaxConcurrentProcesses` |
| High CPU | Decrease `MaxConcurrentProcesses` |
| Frequent timeouts | Increase `ProcessTimeoutMinutes` |
| Too many retries | Decrease `Retry.MaxAttempts` |

---

## Support

### Collecting Diagnostic Information

When reporting issues, provide:

1. **Log files** from the issue timeframe
2. **Configuration** (appsettings.json - remove passwords)
3. **Windows Event Viewer** Application logs
4. **Service status:** `sc query "CIO Manager"`

### Common Error Codes

| Error | Cause | Solution |
|-------|-------|----------|
| `c_result = -1` | Max retries exceeded | Check checkinout.exe, review logs |
| Connection timeout | DB unreachable | Check network, ODBC config |
| Process timeout | checkinout.exe stuck | Check external dependencies |

---

## Quick Reference

```cmd
# Start
sc start "CIO Manager"

# Stop
sc stop "CIO Manager"

# Status
sc query "CIO Manager"

# View logs (PowerShell)
Get-Content C:\Services\CioManager\logs\cio_manager_*.log -Wait -Tail 50

# Restart after config change
sc stop "CIO Manager" && sc start "CIO Manager"
```

