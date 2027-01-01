-- Migration: Expand StudentCode column from NVARCHAR(6) to NVARCHAR(20)
-- Date: 2026-11-27

ALTER TABLE AdmissionProfile
ALTER COLUMN StudentCode NVARCHAR(20) NULL;
