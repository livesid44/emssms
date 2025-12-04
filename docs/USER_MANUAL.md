# Campaign Manager - User Manual

## Table of Contents
1. [Introduction](#introduction)
2. [Getting Started](#getting-started)
3. [User Roles](#user-roles)
4. [Dashboard](#dashboard)
5. [Projects Management](#projects-management)
6. [User Management](#user-management)
7. [Campaign Management](#campaign-management)
8. [Reports & Logs](#reports--logs)
9. [Agent UI](#agent-ui)
10. [Supervisor Dashboard](#supervisor-dashboard)
11. [Platform Settings](#platform-settings)
12. [Troubleshooting](#troubleshooting)

---

## Introduction

Campaign Manager is a comprehensive campaign management platform built with Blazor WebAssembly and ASP.NET Core. It supports multi-tenant operations, email/voice campaigns, and provides role-based access for different user types.

### Key Features
- Multi-tenant architecture with project isolation
- Email and Voice campaign management
- Real-time scheduler with cron-based execution
- Comprehensive reporting and logging
- Role-based access control (RBAC)
- Dark/Light theme support
- Responsive design for mobile and desktop

---

## Getting Started

### Login
1. Navigate to the application URL (e.g., `https://your-domain.com`)
2. Enter your email and password
3. Click **Login**

### Default Credentials
- **SuperAdmin**: `admin@campaignmanager.local` / `Admin@123`

### First-Time Setup
1. Login as SuperAdmin
2. Create a new Project (tenant)
3. Add users to the project
4. Create campaigns and upload data

---

## User Roles

| Role | Description | Access Level |
|------|-------------|--------------|
| **SuperAdmin** | Platform administrator | Full access to all tenants and settings |
| **SubAdmin** | Tenant administrator | Full access within assigned tenant |
| **Supervisor** | Campaign supervisor | Manage campaigns, view reports, monitor agents |
| **Agent** | Call center agent | Access to Agent UI for handling calls |

### Role Permissions Matrix

| Feature | SuperAdmin | SubAdmin | Supervisor | Agent |
|---------|:----------:|:--------:|:----------:|:-----:|
| Projects | ✅ | ❌ | ❌ | ❌ |
| Users | ✅ | ✅ | ❌ | ❌ |
| Campaigns | ✅ | ✅ | ✅ | ❌ |
| Reports | ✅ | ✅ | ✅ | ❌ |
| Agent UI | ✅ | ✅ | ✅ | ✅ |
| Supervisor Dashboard | ✅ | ✅ | ✅ | ❌ |
| Platform Settings | ✅ | ❌ | ❌ | ❌ |

---

## Dashboard

The dashboard provides an overview of campaign performance and key metrics.

### Dashboard Cards
- **Total Campaigns**: Number of active campaigns
- **Active Users**: Users currently logged in
- **Leads Processed**: Total leads processed today
- **Pending Tasks**: Tasks requiring attention

### Navigation
- Use the sidebar menu to navigate between sections
- Click the hamburger icon (☰) to collapse/expand the sidebar
- Use the theme toggle (🌙/☀️) to switch between dark and light modes

---

## Projects Management

*Available to: SuperAdmin only*

Projects represent tenants in the system. Each project has its own users, campaigns, and data.

### Create a New Project
1. Navigate to **Projects** from the sidebar
2. Click **+ Create New Project**
3. Fill in project details:
   - **Name**: Project name
   - **Description**: Brief description
   - **Auth Type**: Local, SAML, or LDAP
   - **Time Zone**: Project time zone
   - **Enable 2FA**: Two-factor authentication requirement
4. Click **Create Project**

### License Management
Each project includes license settings:
- **License Key**: Unique identifier
- **Expiry Date**: License validity
- **Max Users**: Maximum allowed users
- **Max Campaigns**: Maximum allowed campaigns

### SAML/LDAP Configuration
For SSO integration:
1. Select SAML or LDAP as Auth Type
2. Configure the connection settings:
   - **SAML**: Entity ID, Metadata URL, SSO URL, Certificate
   - **LDAP**: Server, Port, Base DN, Bind User DN, Password

---

## User Management

*Available to: SuperAdmin, SubAdmin*

### Create a New User
1. Navigate to **Users** from the sidebar
2. Click **+ Add User**
3. Fill in user details:
   - **Full Name**: User's display name
   - **Email**: Login email address
   - **Role**: Select appropriate role
   - **Password**: Set initial password
4. Click **Create User**

### Edit User
1. Find the user in the list
2. Click the **Edit** button (pencil icon)
3. Modify details as needed
4. Click **Save Changes**

### User Status
- **Active**: User can log in
- **Inactive**: User access is disabled

---

## Campaign Management

*Available to: SuperAdmin, SubAdmin, Supervisor*

### All Campaigns

#### Create a New Campaign
1. Navigate to **Manage Campaign** > **All Campaigns**
2. Click **+ Create Campaign**
3. Fill in campaign details:
   - **Campaign Name**: Descriptive name
   - **Campaign Type**: Email or Voice
   - **Start Date/End Date**: Campaign duration
   - **Daily Start/End Time**: Operating hours
   - **Description**: Campaign details
4. Click **Create Campaign**

#### Campaign Status
- **Active**: Campaign is running
- **Paused**: Campaign is temporarily stopped
- **Completed**: Campaign has ended

### Scheduler

The scheduler controls when campaigns run automatically.

#### Enable Scheduler
1. Navigate to **Manage Campaign** > **Scheduler**
2. Find your campaign
3. Toggle **Enable Scheduler**
4. Set the schedule:
   - **Interval**: Every X minutes/hours
   - **Days**: Which days to run
5. Click **Save**

#### Scheduler Logs
View execution history:
- **Success**: Task completed successfully
- **Failed**: Task encountered an error
- **Running**: Task is currently executing

### Manage Data

Upload and manage campaign leads.

#### Upload Data
1. Navigate to **Manage Campaign** > **Manage Data**
2. Select a campaign
3. Click **Upload Data**
4. Choose your CSV file
5. Map columns to fields
6. Click **Import**

#### Field Mapping
- Map CSV columns to campaign fields
- Required fields: Email (for email campaigns), Phone (for voice campaigns)
- Custom fields can be added in Campaign Settings

---

## Reports & Logs

*Available to: SuperAdmin, SubAdmin, Supervisor*

### Report Types
- **Campaign Performance**: Success rates, delivery statistics
- **Agent Performance**: Calls handled, average duration
- **Scheduler Logs**: Automation execution history
- **System Logs**: Platform activity log

### Filters
- **Date Range**: Select start and end dates
- **Campaign**: Filter by specific campaign
- **Status**: Filter by status type

### Export Reports
1. Configure your report filters
2. Click **Export to CSV** or **Export to PDF**
3. Download the generated file

---

## Agent UI

*Available to: All authenticated users*

The Agent UI is the call center interface for handling leads.

### Agent Workflow
1. Click **Start Working** to begin session
2. View lead information on screen
3. Log call disposition using quick buttons:
   - **Connected**: Lead answered
   - **Not Answered**: No response
   - **Callback**: Schedule callback
   - **Not Interested**: Lead declined
   - **Wrong Number**: Invalid contact
4. Add notes in the Notes section
5. Click **Save & Next** to proceed to next lead

### Status Indicators
- **Ready**: Waiting for next call
- **On Call**: Currently handling a lead
- **Break**: On scheduled break
- **Offline**: Session ended

---

## Supervisor Dashboard

*Available to: SuperAdmin, SubAdmin, Supervisor*

### Agent Monitoring
- View all logged-in agents
- Monitor current status
- View real-time statistics

### Queue Management
- View pending leads
- Reassign leads between agents
- Monitor queue length

### Performance Metrics
- Calls per hour
- Average handling time
- Disposition breakdown

---

## Platform Settings

*Available to: SuperAdmin only*

### SendGrid Configuration
Configure email delivery settings:
1. Navigate to **Platform Settings**
2. Enter your SendGrid API Key
3. Set From Email and From Name
4. Click **Save SendGrid Settings**
5. Click **Test** to verify configuration

### Security Settings
- **Enforce 2FA Globally**: Require two-factor authentication
- **Session Timeout**: Auto-logout after inactivity
- **Password Expiry**: Days until password reset required

### System Email Templates
Customize email templates for:
- **Forgot Password**: Password reset emails
- **Welcome Email**: New user welcome
- **New User Registration**: Account creation notification
- **Project Onboarding**: New project setup with license details

#### Template Placeholders
Templates support dynamic placeholders:
- `{{UserName}}`: Recipient's name
- `{{Email}}`: User's email address
- `{{ResetLink}}`: Password reset URL
- `{{LoginUrl}}`: Application login URL
- `{{ProjectName}}`: Project/tenant name
- `{{LicenseKey}}`: License key
- `{{TempPassword}}`: Temporary password
- `{{Role}}`: User's assigned role

---

## Troubleshooting

### Common Issues

#### Cannot Login
1. Verify email and password are correct
2. Check if account is active
3. Clear browser cache and cookies
4. Try incognito/private browsing mode

#### Page Not Loading
1. Check internet connection
2. Verify the application URL
3. Clear browser cache
4. Try a different browser

#### Scheduler Not Running
1. Verify scheduler is enabled for the campaign
2. Check scheduler logs for errors
3. Verify campaign dates and times
4. Ensure campaign is not paused

#### Data Upload Failing
1. Verify CSV file format
2. Check file size limits
3. Ensure required columns are present
4. Review column mapping

### Error Messages

| Error | Solution |
|-------|----------|
| "Unauthorized" | Login again or check permissions |
| "Not Found" | Verify URL and resource exists |
| "Connection Failed" | Check internet and API server |
| "Validation Error" | Review form input requirements |

### Support
For additional support:
- Contact your system administrator
- Check the application logs
- Review the deployment documentation

---

## Keyboard Shortcuts

| Shortcut | Action |
|----------|--------|
| `Ctrl + S` | Save current form |
| `Esc` | Close modal/popup |
| `Tab` | Navigate between fields |
| `Enter` | Submit form |

---

## Version Information

- **Application Version**: 1.0.0
- **Last Updated**: December 2024
- **Platform**: .NET 8.0, Blazor WebAssembly

---

*© 2024 Protonect Campaign Manager. All rights reserved.*
