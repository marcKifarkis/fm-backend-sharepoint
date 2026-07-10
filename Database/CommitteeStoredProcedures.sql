USE [FM_Portal];
GO

IF OBJECT_ID('dbo.usp_GetCommittees', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_GetCommittees;
GO
CREATE PROCEDURE dbo.usp_GetCommittees
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        CommitteeId,
        CommitteeName,
        Description,
        ParentCommitteeId,
        SortOrder,
        IconKey,
        ColorHex,
        IsActive
    FROM dbo.Committees
    WHERE @IncludeInactive = 1 OR IsActive = 1
    ORDER BY ParentCommitteeId, SortOrder, CommitteeName;
END
GO

IF OBJECT_ID('dbo.usp_GetCommitteeById', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_GetCommitteeById;
GO
CREATE PROCEDURE dbo.usp_GetCommitteeById
    @CommitteeId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        CommitteeId,
        CommitteeName,
        Description,
        ParentCommitteeId,
        SortOrder,
        IconKey,
        ColorHex,
        IsActive
    FROM dbo.Committees
    WHERE CommitteeId = @CommitteeId;
END
GO

IF OBJECT_ID('dbo.usp_CreateCommittee', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_CreateCommittee;
GO
CREATE PROCEDURE dbo.usp_CreateCommittee
    @CommitteeName NVARCHAR(200),
    @Description NVARCHAR(1000) = NULL,
    @ParentCommitteeId INT = NULL,
    @SortOrder INT = 0,
    @IconKey NVARCHAR(80) = NULL,
    @ColorHex NVARCHAR(20) = NULL,
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Committees (
        CommitteeName,
        Description,
        ParentCommitteeId,
        SortOrder,
        IconKey,
        ColorHex,
        IsActive
    )
    VALUES (
        @CommitteeName,
        @Description,
        @ParentCommitteeId,
        @SortOrder,
        @IconKey,
        @ColorHex,
        @IsActive
    );

    SELECT SCOPE_IDENTITY();
END
GO

IF OBJECT_ID('dbo.usp_UpdateCommittee', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_UpdateCommittee;
GO
CREATE PROCEDURE dbo.usp_UpdateCommittee
    @CommitteeId INT,
    @CommitteeName NVARCHAR(200),
    @Description NVARCHAR(1000) = NULL,
    @ParentCommitteeId INT = NULL,
    @SortOrder INT = 0,
    @IconKey NVARCHAR(80) = NULL,
    @ColorHex NVARCHAR(20) = NULL,
    @IsActive BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Committees WHERE CommitteeId = @CommitteeId)
    BEGIN
        RAISERROR('Committee not found', 16, 1);
        RETURN;
    END

    UPDATE dbo.Committees
    SET
        CommitteeName = @CommitteeName,
        Description = @Description,
        ParentCommitteeId = @ParentCommitteeId,
        SortOrder = @SortOrder,
        IconKey = @IconKey,
        ColorHex = @ColorHex,
        IsActive = @IsActive
    WHERE CommitteeId = @CommitteeId;

    SELECT
        CommitteeId,
        CommitteeName,
        Description,
        ParentCommitteeId,
        SortOrder,
        IconKey,
        ColorHex,
        IsActive
    FROM dbo.Committees
    WHERE CommitteeId = @CommitteeId;
END
GO

IF OBJECT_ID('dbo.usp_DeleteCommittee', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_DeleteCommittee;
GO
CREATE PROCEDURE dbo.usp_DeleteCommittee
    @CommitteeId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Committees WHERE CommitteeId = @CommitteeId)
    BEGIN
        RAISERROR('Committee not found', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Committees WHERE ParentCommitteeId = @CommitteeId)
    BEGIN
        RAISERROR('Cannot delete committee with children', 16, 1);
        RETURN;
    END

    DELETE FROM dbo.Committees
    WHERE CommitteeId = @CommitteeId;
END
GO
