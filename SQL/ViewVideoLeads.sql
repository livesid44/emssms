-- =============================================
-- Query: View Video Leads
-- Description: Queries to view and analyze video leads
-- =============================================

-- 1. View all video leads with email details
SELECT 
    vl.Id AS VideoLeadId,
    vl.EmailDumpId,
    vl.InteractionId,
    i.TicketNumber,
    i.Status AS InteractionStatus,
    vl.MobileNumber,
    vl.ProductName,
    vl.CustomerName,
    vl.CustomerEmail,
    vl.ProcessedAt,
    ed.Subject,
    ed.FromEmailId,
    ed.ReceivedDateTimeUtc,
    DATEADD(MINUTE, 330, ed.ReceivedDateTimeUtc) AS ReceivedDateTimeIST
FROM dbo.VideoLeads vl
INNER JOIN dbo.EmailDump ed ON vl.EmailDumpId = ed.Id
LEFT JOIN dbo.Interactions i ON vl.InteractionId = i.Id
ORDER BY vl.ProcessedAt DESC;

-- 2. View video leads without email addresses
SELECT 
    vl.Id AS VideoLeadId,
    vl.MobileNumber,
    vl.ProductName,
    vl.CustomerName,
    vl.InteractionId,
    i.TicketNumber,
    DATEADD(MINUTE, 330, vl.ProcessedAt) AS ProcessedAtIST
FROM dbo.VideoLeads vl
LEFT JOIN dbo.Interactions i ON vl.InteractionId = i.Id
WHERE vl.CustomerEmail IS NULL OR vl.CustomerEmail = ''
ORDER BY vl.ProcessedAt DESC;

-- 3. Count video leads by product
SELECT 
    vl.ProductName,
    COUNT(*) AS LeadCount
FROM dbo.VideoLeads vl
WHERE vl.ProductName IS NOT NULL
GROUP BY vl.ProductName
ORDER BY LeadCount DESC;

-- 4. Video leads received today (IST)
SELECT 
    vl.Id AS VideoLeadId,
    vl.MobileNumber,
    vl.ProductName,
    vl.CustomerName,
    vl.CustomerEmail,
    i.TicketNumber,
    DATEADD(MINUTE, 330, ed.ReceivedDateTimeUtc) AS ReceivedDateTimeIST
FROM dbo.VideoLeads vl
INNER JOIN dbo.EmailDump ed ON vl.EmailDumpId = ed.Id
LEFT JOIN dbo.Interactions i ON vl.InteractionId = i.Id
WHERE CAST(DATEADD(MINUTE, 330, ed.ReceivedDateTimeUtc) AS DATE) = CAST(DATEADD(MINUTE, 330, GETUTCDATE()) AS DATE)
ORDER BY ed.ReceivedDateTimeUtc DESC;

-- 5. Video leads not yet processed into interactions
SELECT 
    vl.Id AS VideoLeadId,
    vl.EmailDumpId,
    vl.MobileNumber,
    vl.ProductName,
    vl.CustomerName,
    vl.CustomerEmail,
    DATEADD(MINUTE, 330, ed.ReceivedDateTimeUtc) AS ReceivedDateTimeIST
FROM dbo.VideoLeads vl
INNER JOIN dbo.EmailDump ed ON vl.EmailDumpId = ed.Id
WHERE vl.InteractionId IS NULL
ORDER BY ed.ReceivedDateTimeUtc DESC;

-- 6. Video lead processing summary
SELECT 
    COUNT(*) AS TotalVideoLeads,
    COUNT(CASE WHEN InteractionId IS NOT NULL THEN 1 END) AS WithInteraction,
    COUNT(CASE WHEN InteractionId IS NULL THEN 1 END) AS WithoutInteraction,
    COUNT(CASE WHEN CustomerEmail IS NOT NULL AND CustomerEmail != '' THEN 1 END) AS WithEmail,
    COUNT(CASE WHEN MobileNumber IS NOT NULL AND MobileNumber != '' THEN 1 END) AS WithMobile,
    MIN(ProcessedAt) AS FirstProcessedUTC,
    MAX(ProcessedAt) AS LastProcessedUTC
FROM dbo.VideoLeads;
