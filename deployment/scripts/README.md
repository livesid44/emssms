# Sample Campaign Data Scripts

This directory contains scripts for generating and managing sample data for testing the Campaign Manager dashboard features.

## Available Scripts

### 1. `generate_sample_campaign_data.sql`
Creates a complete demo environment with new project, campaign, users, and 100K leads.

### 2. `generate_sample_leads_only.sql` 
Adds 100K sample leads to your **existing** campaign (configure Project ID and Campaign ID in the script).

### 3. `cleanup_sample_data.sql`
Removes all sample data created by the generation scripts.

---

## Script 1: Complete Sample Environment

**File**: `generate_sample_campaign_data.sql`

### What It Creates

- **1 Demo Project**: "Sample Demo Project"
- **1 Demo Campaign**: "Demo Payment Reminder Campaign" with 100,000 leads
- **Lead Fields**: Number, emailid, Account_number, Customername, duedate, amount
- **4 Sample Supervisors**: supervisor1@demo.local through supervisor4@demo.local
- **20 Sample Agents**: agent1@demo.local through agent20@demo.local
- **9 Disposition Codes**: CNT, PTP, PAID, RNA, BUSY, NI, CB, INV, DNC
- **~40,000 Lead Dispositions**: Realistic disposition data spread across leads

## How to Run

```powershell
# Using sqlcmd
sqlcmd -S YOUR_SERVER\SQLEXPRESS -d CampaignManagerDB -i deployment\scripts\generate_sample_campaign_data.sql

# Or using SQL Server Management Studio
# 1. Open SSMS
# 2. Connect to your database
# 3. Open the script file
# 4. Execute (F5)
```

## Data Characteristics

### Leads
- **100,000 realistic leads** with Indian names and phone numbers
- Phone numbers: +91XXXXXXXXXX format
- Email addresses: customer{N}@example.com
- Account numbers: AC followed by 10 digits
- Due dates: Random dates within last 90 days
- Amounts: Random values between ₹1,000 and ₹51,000
- **Status distribution**:
  - New, In Progress, Pending, Disposed, Completed, On Hold
- **Email status**: Not Sent, Sent, Delivered, Opened, Clicked
- **Call status**: Not Called, Called, Connected, Busy, No Answer

### Dispositions
- 40% of leads have disposition records
- Assigned to random agents
- Created within last 14 days
- Mix of qualified and non-qualified dispositions
- Some have callback dates

### Users
- Supervisors: supervisor1-4@demo.local (Password: same as other demo users)
- Agents: agent1-20@demo.local (Password: same as other demo users)
- **Note**: These users have demo password hashes and should NOT be used in production

## Dashboard Testing

After running this script, you can test:

1. **Trending Analytics**
   - MTD/YTD comparisons
   - Hourly activity trends
   - Day-over-day comparisons

2. **Breakdowns**
   - By disposition (CNT, PTP, PAID, etc.)
   - By status (New, In Progress, Disposed, etc.)
   - By channel (Email, Voice)
   - By agent (20 agents)
   - By supervisor (4 supervisors)

3. **Filters**
   - Date range filtering
   - Campaign selection
   - Agent/Supervisor filtering

## Performance Note

- Generation takes approximately 2-5 minutes depending on server performance
- Progress is displayed during execution
- Uses batched inserts for optimal performance

---

## Script 2: Add Leads to Existing Campaign

**File**: `generate_sample_leads_only.sql`

### Purpose
Adds 100,000 sample leads to your **existing** campaign without creating a new project or campaign.

### How to Use

1. **Get your Project and Campaign IDs**:
   ```sql
   -- Find your Project ID
   SELECT Id, Name FROM Projects;
   
   -- Find your Campaign ID
   SELECT Id, Name FROM Campaigns WHERE ProjectId = 'your-project-id';
   ```

2. **Edit the script** and replace the placeholder IDs at the top:
   ```sql
   DECLARE @TargetProjectId UNIQUEIDENTIFIER = 'PASTE-YOUR-PROJECT-ID-HERE';
   DECLARE @TargetCampaignId UNIQUEIDENTIFIER = 'PASTE-YOUR-CAMPAIGN-ID-HERE';
   ```

3. **Run the script**:
   ```powershell
   sqlcmd -S YOUR_SERVER\SQLEXPRESS -d CampaignManagerDB -i deployment\scripts\generate_sample_leads_only.sql
   ```

### What It Creates
- 100,000 leads for your campaign
- 20 sample agents (if not already present)
- 9 disposition codes (if not already present)
- ~40,000 dispositions

---

## Script 3: Cleanup Sample Data

**File**: `cleanup_sample_data.sql`

### Purpose
Removes ALL sample data created by the generation scripts.

### How to Run

```powershell
sqlcmd -S YOUR_SERVER\SQLEXPRESS -d CampaignManagerDB -i deployment\scripts\cleanup_sample_data.sql
```

### What It Removes
- All leads from "Demo Payment Reminder Campaign"
- All dispositions for those leads
- Campaign fields
- The demo campaign
- Sample agents (agent1-20@demo.local)
- Sample supervisors (supervisor1-4@demo.local)
- Sample disposition codes
- The "Sample Demo Project"

**Note**: This script is safe to run multiple times. It will only delete data it recognizes as sample data.

## Security Warning

⚠️ **IMPORTANT**: This script creates users with demo password hashes. These are NOT secure and should NEVER be used in production environments. This data is for TESTING AND DEVELOPMENT ONLY.
