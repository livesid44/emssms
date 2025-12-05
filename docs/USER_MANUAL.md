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
9. [Custom Reports](#custom-reports)
10. [Agent UI](#agent-ui)
11. [Supervisor Dashboard](#supervisor-dashboard)
12. [Chat System](#chat-system)
13. [Platform Settings](#platform-settings)
14. [Compliance & Data Security](#compliance--data-security)
15. [Troubleshooting](#troubleshooting)

---

## Introduction

Campaign Manager is a comprehensive, enterprise-grade campaign management platform built with Blazor WebAssembly and ASP.NET Core. It is designed for organizations that need to manage multi-channel marketing campaigns (Email, Voice, SMS) while maintaining strict data security and regulatory compliance. The platform supports multi-tenant operations, allowing multiple organizations or departments to operate independently within the same system while sharing infrastructure.

### Key Features
- **Multi-tenant Architecture**: Complete project/tenant isolation with separate user bases, campaigns, and data
- **Email and Voice Campaign Management**: Create, schedule, and monitor campaigns across multiple channels
- **Real-time Scheduler**: Automated campaign execution with cron-based scheduling and retry logic
- **Comprehensive Reporting**: Built-in reports, custom report builder, and scheduled report delivery via email
- **Role-based Access Control (RBAC)**: Four distinct user roles with granular permissions
- **Compliance Support**: Built-in HIPAA, GDPR, and DPDPA compliance configuration and tracking
- **Data Encryption**: AES-256, AES-128, and RSA-2048 encryption for sensitive data
- **Real-time Chat**: Supervisor-to-agent communication system
- **Dark/Light Theme Support**: User preference for visual comfort
- **Responsive Design**: Full functionality on desktop, tablet, and mobile devices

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

Projects represent tenants in the system. Each project operates as an isolated environment with its own users, campaigns, data, and configuration settings. This multi-tenant architecture ensures that data from one project is never accessible to users of another project.

### Create a New Project
1. Navigate to **Projects** from the sidebar
2. Click **+ Create New Project**
3. Fill in the **Basic Information**:
   - **Name**: A unique, descriptive project name (e.g., "Marketing Team Q1 2024")
   - **Description**: Brief description of the project's purpose
   - **Auth Type**: Choose authentication method:
     - **Local**: Standard email/password authentication
     - **SAML**: Single Sign-On via SAML 2.0 identity provider
     - **LDAP**: Active Directory/LDAP authentication
   - **Time Zone**: Project operating time zone (affects scheduling)
   - **Enable 2FA**: Require two-factor authentication for all users

### Compliance Requirements
Configure regulatory compliance settings for the project:

#### HIPAA (Health Insurance Portability and Accountability Act)
- Required for healthcare-related campaigns in the United States
- Ensures Protected Health Information (PHI) is handled properly
- Requires encryption, access controls, and audit logging
- Key requirements:
  - All data at rest must be encrypted
  - Access must be logged and auditable
  - Business Associate Agreements (BAAs) required with vendors
  - Minimum necessary data access principle

#### GDPR (General Data Protection Regulation)
- Required for campaigns targeting EU residents
- Provides data subjects with rights over their personal data
- Key requirements:
  - Explicit consent required before data processing
  - Right to access, rectify, and erase personal data
  - Data breach notification within 72 hours
  - Data Protection Impact Assessments for high-risk processing
  - Appointment of Data Protection Officer (DPO) if applicable

#### DPDPA (Digital Personal Data Protection Act)
- Required for campaigns targeting Indian residents
- India's comprehensive data protection framework
- Key requirements:
  - Valid consent for data processing
  - Data principal rights (access, correction, erasure)
  - Data localization requirements for certain categories
  - Significant data fiduciaries have enhanced obligations

### Data Encryption Settings
Protect sensitive project data with encryption:

1. **Enable Data Encryption**: Toggle to activate encryption
2. **Encryption Algorithm**: Choose from:
   - **AES-256**: Recommended for maximum security (256-bit key)
   - **AES-128**: Faster processing, still highly secure (128-bit key)
   - **RSA-2048**: Asymmetric encryption for key exchange scenarios
3. **Encryption Key**: 
   - Enter your own key or click **Generate Key** for a secure random key
   - Store this key securely - it cannot be recovered if lost
   - Sample format displayed for reference

### License Management
Each project includes license settings:
- **License Key**: Unique identifier for the project license
- **Expiry Date**: License validity period
- **Max Users**: Maximum allowed users in the project
- **Max Campaigns**: Maximum allowed active campaigns

### SAML/LDAP Configuration
For enterprise SSO integration:

#### SAML Configuration
1. Select **SAML** as Auth Type
2. Configure settings:
   - **Entity ID**: Your application's unique identifier
   - **Metadata URL**: Identity provider metadata endpoint
   - **SSO URL**: Single Sign-On service endpoint
   - **Certificate**: X.509 certificate for signature verification

#### LDAP Configuration
1. Select **LDAP** as Auth Type
2. Configure settings:
   - **Server**: LDAP server hostname or IP
   - **Port**: Connection port (typically 389 or 636 for SSL)
   - **Base DN**: Base Distinguished Name for user search
   - **Bind User DN**: DN of account used for binding
   - **Bind Password**: Password for bind account

---

## User Management

*Available to: SuperAdmin, SubAdmin*

Users are the people who access the Campaign Manager platform. Each user belongs to a specific project (tenant) and has a role that determines their permissions and capabilities.

### Create a New User
1. Navigate to **Users** from the sidebar
2. Click **+ Add User**
3. Fill in user details:
   - **Full Name**: User's display name (appears in UI and reports)
   - **Email**: Login email address (must be unique within the project)
   - **Role**: Select the appropriate role:
     - **SubAdmin**: Full access within the project
     - **Supervisor**: Manage campaigns and monitor agents
     - **Agent**: Access to Agent UI only
   - **Supervisor**: Assign a supervisor (for agents)
   - **Password**: Set initial password (user can change later)
4. Click **Create User**

### User Details

#### Profile Information
- **Full Name**: Display name throughout the system
- **Email**: Primary identifier and login credential
- **Role**: Determines access permissions
- **Supervisor**: Reporting hierarchy (for agents)
- **Status**: Active or Inactive

#### Account Security
- **Password**: Can be reset by admin or user
- **Two-Factor Authentication**: If enabled for the project
- **Last Login**: Timestamp of most recent access
- **Failed Attempts**: Count of failed login attempts

### Edit User
1. Find the user in the list using search or filters
2. Click the **Edit** button (pencil icon)
3. Modify details as needed
4. Click **Save Changes**

### User Status
- **Active**: User can log in and access the system
- **Inactive**: User access is disabled (account preserved for records)

### Bulk User Operations
- **Import Users**: Upload CSV file with user data
- **Export Users**: Download user list to CSV
- **Bulk Status Change**: Activate or deactivate multiple users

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

The Reports section provides comprehensive insights into campaign performance, agent productivity, and system activity. Reports can be viewed in real-time, exported to various formats, or scheduled for automated delivery.

### Standard Report Types

#### Campaign Performance Report
Analyze the effectiveness of your campaigns:
- **Delivery Statistics**: Sent, delivered, bounced, failed counts
- **Engagement Metrics**: Open rates, click rates, response rates
- **Conversion Tracking**: Leads converted, revenue generated
- **Timeline Analysis**: Performance trends over time
- **A/B Test Results**: Compare different campaign variants

#### Agent Performance Report
Monitor and optimize agent productivity:
- **Call Metrics**: Total calls, average duration, calls per hour
- **Disposition Breakdown**: Connected, not answered, callbacks, etc.
- **Quality Scores**: If call scoring is enabled
- **Productivity Trends**: Performance over time periods
- **Comparison Analysis**: Compare agents within the same team

#### Scheduler Logs
Review automated task execution:
- **Execution History**: When tasks ran and their duration
- **Success/Failure Status**: Outcome of each execution
- **Error Details**: Detailed error messages for failed tasks
- **Retry Attempts**: Number of retries and final outcome
- **Queue Status**: Pending tasks and estimated completion

#### System Logs
Platform activity and audit trail:
- **User Activity**: Logins, logouts, actions performed
- **API Calls**: External API interactions and responses
- **Configuration Changes**: Who changed what settings and when
- **Security Events**: Failed login attempts, permission denials
- **Data Operations**: Import, export, and deletion activities

### Report Filters
Customize reports with powerful filters:
- **Date Range**: Flexible date selection (today, last 7 days, last 30 days, custom)
- **Campaign Filter**: Focus on specific campaigns or all campaigns
- **User Filter**: Filter by specific agents or supervisors
- **Status Filter**: Show only specific disposition types
- **Time of Day**: Analyze performance by hour

### Export Options
Export reports in multiple formats:
- **CSV**: For spreadsheet analysis and data manipulation
- **PDF**: For professional reports and presentations
- **Excel**: Formatted with charts and formatting preserved
- **Email**: Send directly to stakeholders

---

## Custom Reports

*Available to: SuperAdmin, SubAdmin, Supervisor*

The Custom Reports feature allows you to build tailored reports by selecting specific data tables, columns, and filters. Save reports for repeated use and schedule automated email delivery.

### Creating a Custom Report

#### Step 1: Select Data Tables
Choose one or more tables to include in your report:
- **Campaigns**: Campaign details, status, dates, settings
- **Leads**: Contact information, disposition, outcomes
- **Dispositions**: Call/contact outcomes and timestamps
- **Users**: Agent and user information
- **Scheduler Logs**: Automated task execution history

*Tip: Select multiple tables to create comprehensive cross-referenced reports*

#### Step 2: Choose Columns
After selecting tables, pick specific columns to include:
- Check/uncheck columns from each selected table
- Column names are prefixed with table name for clarity
- Selected columns appear in the order chosen

*Example columns: Campaign.Name, Leads.PhoneNumber, Dispositions.Status, Users.FullName*

#### Step 3: Apply Filters
Narrow down your data:
- **Campaign Filter**: Select a specific campaign or "All Campaigns"
- **Start Date**: Include records from this date
- **End Date**: Include records up to this date

#### Step 4: Generate Report
1. Click **Generate Report** button
2. Wait for processing (spinner indicates progress)
3. Preview data appears in a table below

### Preview and Validate
Before saving, review your report:
- Check that all expected columns appear
- Verify data looks correct
- Adjust filters if needed and regenerate

### Saving Custom Reports

#### Save for Personal Use
1. After generating, click **Save Report**
2. Enter a descriptive report name (e.g., "Weekly Agent Performance")
3. Reports are saved to your personal report library

#### Schedule Email Delivery
Have reports automatically sent to your email:
1. Check **Enable Email Scheduling**
2. Select frequency:
   - **Daily**: Report sent every day at midnight
   - **Weekly**: Report sent every Monday morning
   - **Monthly**: Report sent on the 1st of each month
3. Enter recipient email address
4. Click **Save Report**

### Managing Saved Reports

#### My Saved Reports
View all your saved reports in the "My Saved Reports" section:
- Report name and creation date displayed
- Scheduling status indicated

#### Run a Saved Report
1. Find your report in the list
2. Click **Run** button
3. Report generates with current data using saved configuration

#### Edit Report Configuration
1. Click **Edit** button on saved report
2. Modify tables, columns, or filters
3. Save changes

#### Delete a Report
1. Click **Delete** button
2. Confirm deletion in dialog
3. Report is permanently removed

### Compliance Report

A special pre-built report showing compliance status across campaigns:

#### What It Shows
- Campaign name and type
- Selected compliance requirements (HIPAA, GDPR, DPDPA)
- Data encryption status
- Number of records in each campaign
- Last updated timestamp

#### How to Access
1. Navigate to **Reports**
2. Click **Compliance Report** tab
3. View the compliance matrix

---

## Agent UI

*Available to: All authenticated users*

The Agent UI is the dedicated call center interface designed for handling leads efficiently. It provides a clean, focused workspace with all necessary information and controls at the agent's fingertips.

### Accessing Agent UI
1. Log in with your credentials
2. Navigate to **Agent UI** from the sidebar, or
3. Access directly via the Agent Popup URL if provided by supervisor

### Agent Workflow

#### Starting Your Shift
1. Click **Start Working** to begin your session
2. System marks you as "Ready" and assigns leads
3. First lead information appears on screen

#### Handling a Lead
1. **Review Lead Information**:
   - Contact name, phone, email
   - Previous interaction history
   - Custom fields relevant to campaign
   
2. **Make Contact**: Dial the displayed phone number

3. **Log Disposition**: After contact attempt, select outcome:
   - **Connected**: Successfully spoke with lead
   - **Not Answered**: No answer after multiple rings
   - **Voicemail**: Left voicemail message
   - **Callback**: Lead requested callback at specific time
   - **Not Interested**: Lead declined offer
   - **Wrong Number**: Number is incorrect or disconnected
   - **DNC (Do Not Call)**: Lead requested removal from list

4. **Add Notes**: Document important information in Notes section

5. **Save & Next**: Click to save disposition and receive next lead

### Chat with Supervisor
Communicate with your supervisor without leaving the interface:
1. Click the **Chat** button or panel
2. Type your message
3. Press Enter or click Send
4. Messages appear in real-time
5. Supervisor can respond instantly

### Status Indicators
Your current status is displayed and tracked:
- **Ready**: Available for next lead
- **On Call**: Currently handling a lead
- **Wrap-up**: Completing notes after call
- **Break**: On scheduled break
- **Offline**: Session ended

### Taking Breaks
1. Click **Take Break** button
2. Select break type (Short, Lunch, etc.)
3. Click **Return** when ready to resume

### Ending Your Shift
1. Complete current lead if any
2. Click **End Session**
3. Confirm when prompted

---

## Supervisor Dashboard

*Available to: SuperAdmin, SubAdmin, Supervisor*

The Supervisor Dashboard provides real-time visibility into agent activity, queue status, and team performance. Supervisors can monitor, coach, and manage their team from this central interface.

### Dashboard Overview
The main dashboard displays:
- **Active Agents**: Count of currently logged-in agents
- **Agents on Call**: Number currently handling leads
- **Leads in Queue**: Pending leads awaiting assignment
- **Today's Performance**: Quick stats for the day

### Agent Monitoring

#### Agent Status Panel
View all agents and their current status:
- Agent name and photo
- Current status (Ready, On Call, Break, etc.)
- Current lead being handled (if any)
- Duration in current status
- Online/Offline indicator

#### Performance Metrics per Agent
- Calls handled today
- Average handle time
- Conversion rate
- Quality score (if enabled)

### Chat with Agents

#### Individual Chat
1. Click on an agent in the Agent Panel
2. Chat window opens for that agent
3. Type message and press Enter
4. Messages delivered in real-time
5. Unread message count displayed

#### Chat Features
- **Real-time messaging**: Instant delivery
- **Message history**: View past conversations
- **Online indicators**: See who's available
- **Unread badges**: Quick view of pending messages
- **Auto-refresh**: Updates every 30 seconds

### Queue Management

#### View Queue
- Total leads pending
- Leads by campaign
- Estimated wait time
- Priority indicators

#### Queue Actions
- **Reassign Lead**: Move lead to different agent
- **Prioritize**: Move lead to front of queue
- **Remove**: Remove lead from queue with reason
- **Preview**: View lead details without assignment

### Performance Metrics

#### Team Statistics
- Total calls handled
- Average handle time
- Calls per hour (CPH)
- Disposition breakdown

#### Real-time Monitoring
- Active call count
- Wrap-up time averages
- Break time utilization
- Idle time tracking

---

## Chat System

*Available to: Supervisors and Agents*

The built-in chat system enables real-time communication between supervisors and agents without interrupting workflow.

### For Supervisors

#### Starting a Chat
1. Open Supervisor Dashboard
2. Find the agent in the Agent Panel
3. Click on agent name or chat icon
4. Chat window opens
5. Type message and send

#### Chat Features
- View all agents with chat history
- Unread message count per agent
- Online/offline status indicators
- Message timestamps
- Auto-refresh every 30 seconds

### For Agents

#### Accessing Chat
1. In Agent UI, locate the Chat section
2. Messages from supervisor appear automatically
3. Type response and press Enter
4. Message delivered instantly

#### Chat Notifications
- Visual indicator for new messages
- Sound notification (if enabled)
- Unread count badge

### Best Practices
- Keep messages brief and professional
- Use for quick questions and updates
- Document important information in lead notes
- Don't share sensitive data via chat

---

## Platform Settings

*Available to: SuperAdmin only*

Platform Settings control system-wide configuration including email delivery, security policies, and system email templates.

### SendGrid Configuration
Configure email delivery for campaigns and system notifications:
1. Navigate to **Platform Settings**
2. Find the **SendGrid Configuration** section
3. Enter your SendGrid API Key
4. Set **From Email**: Address emails are sent from
5. Set **From Name**: Display name for sender
6. Click **Save SendGrid Settings**
7. Click **Test** to send a test email

### Security Settings
- **Enforce 2FA Globally**: Require two-factor authentication for all users
- **Session Timeout**: Auto-logout after inactivity (minutes)
- **Password Expiry**: Days until password reset required
- **Minimum Password Length**: Required password complexity
- **Failed Login Lockout**: Lock account after X failed attempts

### System Email Templates

The platform includes four pre-configured email templates for system communications. Each template can be customized with your branding and messaging.

#### Template Types

##### 1. Forgot Password
**Purpose**: Sent when a user requests a password reset
**Best Practices**:
- Include clear reset instructions
- Add security warning about not sharing the link
- Set link expiration reminder
- Provide support contact

**Available Placeholders**:
- `{{UserName}}` - Recipient's full name
- `{{Email}}` - User's email address
- `{{ResetLink}}` - Password reset URL (expires in 24 hours)
- `{{SupportEmail}}` - Platform support email

##### 2. Welcome Email
**Purpose**: Sent when a new user account is created
**Best Practices**:
- Warmly welcome the new user
- Explain key features they can access
- Include login instructions
- Offer getting started tips

**Available Placeholders**:
- `{{UserName}}` - New user's full name
- `{{Email}}` - User's email address
- `{{LoginUrl}}` - Application login page
- `{{ProjectName}}` - Assigned project/tenant name
- `{{Role}}` - User's assigned role

##### 3. New User Registration
**Purpose**: Sent with temporary credentials for new accounts
**Best Practices**:
- Clearly display temporary password
- Emphasize password change requirement
- Include first login instructions
- Add security reminders

**Available Placeholders**:
- `{{UserName}}` - New user's full name
- `{{Email}}` - Login email address
- `{{TempPassword}}` - Temporary password (one-time use)
- `{{LoginUrl}}` - Application login page
- `{{Role}}` - Assigned role
- `{{ProjectName}}` - Project/tenant name

##### 4. Project Onboarding
**Purpose**: Sent when a new project/tenant is created
**Best Practices**:
- Include license key prominently
- List setup steps clearly
- Provide admin contact
- Set expectations for next steps

**Available Placeholders**:
- `{{ProjectName}}` - New project name
- `{{LicenseKey}}` - Project license key
- `{{ExpiryDate}}` - License expiration date
- `{{MaxUsers}}` - Maximum users allowed
- `{{MaxCampaigns}}` - Maximum campaigns allowed
- `{{AdminEmail}}` - Project admin email
- `{{LoginUrl}}` - Platform login URL

#### Managing Templates

##### Edit a Template
1. Click on the template card
2. Modify subject line and body content
3. Use placeholders from the list provided
4. Click **Save Template**

##### Preview Template
1. Click **Preview** button
2. View rendered template with sample data
3. Verify formatting and layout

##### Reset to Default
1. Click **Reset to Default** button
2. Confirm the action
3. Template reverts to original content

---

## Compliance & Data Security

Campaign Manager includes robust features for maintaining regulatory compliance and protecting sensitive data.

### Compliance Framework Support

#### HIPAA Compliance
For healthcare-related campaigns:
- **Data Encryption**: All PHI encrypted at rest and in transit
- **Access Controls**: Role-based access with audit logging
- **Audit Trail**: Complete record of data access and modifications
- **Data Minimization**: Collect only necessary information
- **Breach Notification**: Built-in incident response workflow

#### GDPR Compliance
For EU data processing:
- **Consent Management**: Track and verify consent
- **Data Subject Rights**: Support for access, rectification, erasure
- **Data Portability**: Export data in standard formats
- **Privacy by Design**: Built-in privacy protections
- **DPO Tools**: Data Protection Officer dashboard

#### DPDPA Compliance
For Indian data protection:
- **Data Localization**: Configure data storage location
- **Consent Recording**: Documented consent mechanisms
- **Data Principal Rights**: Full support for individual rights
- **Notice Requirements**: Template-based privacy notices

### Data Encryption

#### Project-Level Encryption
1. Enable in Project Settings
2. Select algorithm (AES-256 recommended)
3. Generate or enter encryption key
4. All new data automatically encrypted

#### Campaign Delivery Encryption
Protect data during API delivery:
1. Open Campaign API Settings
2. Enable Delivery Encryption
3. Choose fields to encrypt, OR
4. Select "Encrypt Entire Payload"
5. Data encrypted before transmission

#### Key Management Best Practices
- Store encryption keys securely (not in code)
- Rotate keys periodically
- Maintain key backup in secure location
- Document key usage and access

### Audit Logging
All significant actions are logged:
- User logins and logouts
- Data access and modifications
- Configuration changes
- API calls and responses
- Compliance-relevant activities

---

## Troubleshooting

### Common Issues

#### Cannot Login
1. Verify email and password are correct
2. Check if account is active (contact admin)
3. Clear browser cache and cookies
4. Try incognito/private browsing mode
5. Check if 2FA is required and use authenticator app
6. Verify your project/tenant is still active

#### Page Not Loading
1. Check internet connection
2. Verify the application URL is correct
3. Clear browser cache (Ctrl+Shift+Delete)
4. Try a different browser (Chrome, Edge, Firefox recommended)
5. Disable browser extensions temporarily
6. Check if the API server is running

#### Sidebar Not Collapsing Properly
1. Clear browser cache completely
2. Hard refresh the page (Ctrl+F5)
3. Check if custom CSS is interfering
4. Try a different browser

#### Scheduler Not Running
1. Verify scheduler is enabled for the campaign
2. Check scheduler logs for error messages
3. Verify campaign start/end dates include today
4. Check campaign daily operating hours
5. Ensure campaign status is "Active" not "Paused"
6. Verify the scheduler service is running on the server

#### Data Upload Failing
1. Verify CSV file format (UTF-8 encoding recommended)
2. Check file size limits (max 10MB typically)
3. Ensure required columns are present:
   - Email campaigns: Email column required
   - Voice campaigns: Phone column required
4. Review column mapping carefully
5. Check for special characters in data
6. Ensure no duplicate headers

#### Chat Not Working
1. Verify both users are logged in
2. Check if chat API endpoint is accessible
3. Clear browser cache and refresh
4. Ensure proper CORS configuration on API
5. Check browser console for errors

#### Reports Not Generating
1. Select at least one data table
2. Select at least one column
3. Ensure date range is valid
4. Check if campaign filter returns data
5. Wait for loading indicator to complete
6. Check browser console for errors

#### Email Templates Not Sending
1. Verify SendGrid API key is correct
2. Test SendGrid configuration with Test button
3. Check sender email is verified in SendGrid
4. Review email logs for errors
5. Ensure placeholders are correctly formatted

### Error Messages

| Error | Cause | Solution |
|-------|-------|----------|
| "Unauthorized" | Session expired or invalid | Login again |
| "Forbidden" | Insufficient permissions | Contact admin for access |
| "Not Found" | Resource doesn't exist | Verify URL and resource |
| "Connection Failed" | Network or server issue | Check internet and API server |
| "Validation Error" | Invalid form input | Review error details and fix |
| "CORS Error" | Cross-origin blocked | Update API CORS settings |
| "Unexpected token '<'" | IIS path incorrect | Verify physical path includes \wwwroot |

### Performance Tips
- Use date filters to limit data in reports
- Close unused browser tabs
- Use Chrome or Edge for best performance
- Clear browser cache periodically
- Limit concurrent users per campaign

### Support
For additional support:
- Contact your system administrator
- Check the application logs (API logs folder)
- Review the deployment documentation
- Check browser developer console (F12) for errors

---

## Keyboard Shortcuts

| Shortcut | Action |
|----------|--------|
| `Ctrl + S` | Save current form |
| `Esc` | Close modal/popup |
| `Tab` | Navigate between fields |
| `Shift + Tab` | Navigate backwards |
| `Enter` | Submit form / Send chat message |
| `F5` | Refresh page |
| `Ctrl + F5` | Hard refresh (clear cache) |

---

## Glossary

| Term | Definition |
|------|------------|
| **Campaign** | A marketing initiative with scheduled message delivery |
| **Lead** | A contact record with phone/email for outreach |
| **Disposition** | The outcome of a contact attempt |
| **Tenant** | An isolated organizational unit (Project) |
| **Scheduler** | Automated system for timed campaign execution |
| **RBAC** | Role-Based Access Control |
| **PHI** | Protected Health Information (HIPAA) |
| **DPO** | Data Protection Officer (GDPR) |
| **2FA** | Two-Factor Authentication |
| **SSO** | Single Sign-On |

---

## Version Information

- **Application Version**: 1.0.0
- **Last Updated**: December 2024
- **Platform**: .NET 8.0, Blazor WebAssembly
- **Database**: SQL Server / SQL Express
- **Supported Browsers**: Chrome, Edge, Firefox, Safari

---

*© 2024 Campaign Manager. All rights reserved.*
