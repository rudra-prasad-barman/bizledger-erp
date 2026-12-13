-- 38 (2026-12-12, owner request): messages sent from the public website (/site/).
-- The website no longer shows the owner's phone / WhatsApp number; visitors send a booking request,
-- a feed price question or a general message instead, and the owner reads them in
-- Admin > Portfolio > Messages. Re-runnable (IF NOT EXISTS), safe on existing and fresh databases.

CREATE TABLE IF NOT EXISTS tbl_portfolio_message (
    message_id    BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id    INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    topic         VARCHAR(10) NOT NULL DEFAULT 'GENERAL'
                  CHECK (topic IN ('BOOKING', 'FEED', 'GENERAL')),
    subject       VARCHAR(120),            -- car model or feed name the message is about
    sender_name   VARCHAR(80)  NOT NULL,
    sender_phone  VARCHAR(20)  NOT NULL,
    pickup        VARCHAR(150),
    destination   VARCHAR(150),
    travel_date   DATE,
    message_text  VARCHAR(1000),
    sender_ip     VARCHAR(45),
    is_read       BOOLEAN NOT NULL DEFAULT FALSE,
    created_at    TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_portfolio_message_company_created
    ON tbl_portfolio_message (company_id, created_at DESC);
