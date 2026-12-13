-- =====================================================================
-- BizLedger ERP - TABLE DEFINITIONS
-- File order: 1 of 4 (table.txt, fn.txt, sp.txt, data.txt)
-- PostgreSQL 13+
--
-- Conventions:
--   money      NUMERIC(14,2)     quantity   NUMERIC(14,3)
--   every business table carries company_id (multi-tenant)
--   tbl_manu is global by design (menus are system configuration)
--
-- The company_id columns and tbl_code_sequence, which were previously
-- added with ALTER TABLE, are now part of the CREATE statements. This
-- avoids NOT NULL failures on existing rows.
-- =====================================================================


-- ---------------------------------------------------------------------
-- 1. COMPANY
-- ---------------------------------------------------------------------
CREATE TABLE tbl_company_profile (
    company_id              INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_name            VARCHAR(200) NOT NULL,
    mailing_name            VARCHAR(200),
    company_short_name      VARCHAR(60),
    address                 TEXT,
    country                 VARCHAR(60) NOT NULL DEFAULT 'India',
    pincode                 VARCHAR(10),
    telephone_no            VARCHAR(30),
    fax_no                  VARCHAR(30),
    website                 VARCHAR(200),
    company_email           VARCHAR(150),
    company_owner_name      VARCHAR(150),
    company_mobile_no       VARCHAR(30),
    company_establish_date  DATE,
    books_beginning_from    DATE,
    financial_year_from     DATE,
    maintain_accounts       BOOLEAN NOT NULL DEFAULT TRUE,
    maintain_inventory      BOOLEAN NOT NULL DEFAULT TRUE,
    maintain_godowns        BOOLEAN NOT NULL DEFAULT FALSE,
    logo_url                TEXT,                     -- relative path, e.g. /client/1/logo.png
    login_background_url    TEXT,                     -- relative path, e.g. /client/1/login-bg.jpg
    login_bg_opacity        NUMERIC(3,2) NOT NULL DEFAULT 0.15
                            CHECK (login_bg_opacity BETWEEN 0 AND 1),
    financial_year_label    VARCHAR(10),              -- e.g. '26-27'
    business_type_label     VARCHAR(100),             -- e.g. 'Fish Feed Trading'
    company_qr_path         TEXT,
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE tbl_godown_master (
    godown_id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    godown_name     VARCHAR(100) NOT NULL,
    is_default      BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_godown_name UNIQUE (company_id, godown_name),
    CONSTRAINT uq_godown_company_id UNIQUE (company_id, godown_id)
);
CREATE UNIQUE INDEX uq_godown_default_company
    ON tbl_godown_master (company_id) WHERE is_default;

CREATE TABLE tbl_company_details (
    details_id                  INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id                  INT NOT NULL UNIQUE
                                REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    gstin_uin                   VARCHAR(15) CHECK (gstin_uin IS NULL OR length(gstin_uin) = 15),
    pan_no                      VARCHAR(10) CHECK (pan_no IS NULL OR length(pan_no) = 10),
    cin_no                      VARCHAR(21),
    fssai_lic_no                VARCHAR(14),
    state_name                  VARCHAR(60),
    state_code                  VARCHAR(2),
    gst_registration_type       VARCHAR(20) NOT NULL DEFAULT 'REGULAR'
                                CHECK (gst_registration_type IN ('REGULAR','COMPOSITION','UNREGISTERED')),
    enable_gst                  BOOLEAN NOT NULL DEFAULT TRUE,
    eway_bill_threshold         NUMERIC(14,2) NOT NULL DEFAULT 50000
                                CHECK (eway_bill_threshold >= 0),
    enable_reverse_charge       BOOLEAN NOT NULL DEFAULT FALSE,
    composition_tax_rate        NUMERIC(5,2) NOT NULL DEFAULT 0
                                CHECK (composition_tax_rate >= 0),
    authorised_signatory_name   VARCHAR(150),
    invoice_footer_note         TEXT
);

CREATE TABLE acc_financial_year (
    fy_id           INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    fy_label        VARCHAR(10) NOT NULL,              -- '26-27'
    start_date      DATE NOT NULL,
    end_date        DATE NOT NULL,
    is_closed       BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_fy_label UNIQUE (company_id, fy_label),
    CONSTRAINT ck_fy_dates CHECK (end_date > start_date)
);

CREATE TABLE tbl_code_sequence (
    series_id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    fy_id           INT NOT NULL REFERENCES acc_financial_year(fy_id) ON DELETE CASCADE,
    entity_code     VARCHAR(10) NOT NULL DEFAULT '',
    voucher_type    VARCHAR(20) NOT NULL,
    prefix          VARCHAR(20) NOT NULL DEFAULT '',
    last_no         INT NOT NULL DEFAULT 0 CHECK (last_no >= 0),
    pad_length      INT NOT NULL DEFAULT 4 CHECK (pad_length BETWEEN 1 AND 10),
    CONSTRAINT uq_code_sequence_type UNIQUE (company_id, fy_id, voucher_type),
    CONSTRAINT ck_code_sequence_entity CHECK (
        entity_code = '' OR entity_code IN ('PTR','DST','VND','CUST','EMP','STK'))
);
CREATE UNIQUE INDEX uq_code_sequence_entity
    ON tbl_code_sequence (company_id, fy_id, entity_code)
    WHERE entity_code <> '';


-- ---------------------------------------------------------------------
-- 2. CHART OF ACCOUNTS
-- ---------------------------------------------------------------------
CREATE TABLE acc_account_group (
    group_id                INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id              INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    group_name              VARCHAR(100) NOT NULL,
    parent_group_id         INT REFERENCES acc_account_group(group_id),
    parent_primary          VARCHAR(40),
    nature                  VARCHAR(10) NOT NULL
                            CHECK (nature IN ('ASSET','LIABILITY','INCOME','EXPENSE')),
    affects_gross_profit    BOOLEAN NOT NULL DEFAULT FALSE,
    is_system               BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_group_name UNIQUE (company_id, group_name)
);

CREATE TABLE acc_cost_center (
    cost_center_id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id              INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    center_name             VARCHAR(100) NOT NULL,
    parent_cost_center_id   INT REFERENCES acc_cost_center(cost_center_id),
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_cost_center UNIQUE (company_id, center_name)
);

CREATE TABLE acc_ledger (
    ledger_id               INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id              INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode                   VARCHAR(20) NOT NULL,
    ledger_name             VARCHAR(150) NOT NULL,
    alias                   VARCHAR(150),
    ledger_code             VARCHAR(30),                 -- SYS_* for system ledgers
    group_id                INT NOT NULL REFERENCES acc_account_group(group_id),
    maintain_bill_by_bill   BOOLEAN NOT NULL DEFAULT FALSE,
    country                 VARCHAR(60) NOT NULL DEFAULT 'India',
    mailing_address         TEXT,
    pincode                 VARCHAR(10),
    state_name              VARCHAR(60),
    pan_no                  VARCHAR(10),
    gstin_uin               VARCHAR(15),
    registration_type       VARCHAR(20)
                            CHECK (registration_type IS NULL OR registration_type IN
                                ('REGULAR','COMPOSITION','UNREGISTERED','CONSUMER')),
    bank_account_holder     VARCHAR(150),
    bank_account_no         VARCHAR(30),
    bank_ifsc               VARCHAR(11),
    bank_name               VARCHAR(100),
    bank_branch             VARCHAR(100),
    phone_no                VARCHAR(30),
    email                   VARCHAR(150),
    opening_balance         NUMERIC(14,2) NOT NULL DEFAULT 0,
    opening_balance_type    CHAR(2) NOT NULL DEFAULT 'Dr' CHECK (opening_balance_type IN ('Dr','Cr')),
    is_system               BOOLEAN NOT NULL DEFAULT FALSE,
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_ledger_name UNIQUE (company_id, ledger_name),
    CONSTRAINT uq_ledger_company_id UNIQUE (company_id, ledger_id)
);
CREATE UNIQUE INDEX uq_ledger_code ON acc_ledger (company_id, ledger_code)
    WHERE ledger_code IS NOT NULL;

CREATE TABLE acc_tax_rate_master (
    tax_rate_id         INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    tax_type_label      VARCHAR(60) NOT NULL,
    gst_rate            NUMERIC(5,2) NOT NULL CHECK (gst_rate >= 0),
    cgst_rate           NUMERIC(5,2) NOT NULL DEFAULT 0,
    sgst_rate           NUMERIC(5,2) NOT NULL DEFAULT 0,
    igst_rate           NUMERIC(5,2) NOT NULL DEFAULT 0,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT ck_tax_split CHECK (
        cgst_rate + sgst_rate = gst_rate
        AND (igst_rate = gst_rate OR igst_rate = 0)),
    CONSTRAINT uq_tax_label UNIQUE (company_id, tax_type_label)
);

CREATE TABLE acc_company_bank (
    account_id              INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id              INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode                   VARCHAR(20) NOT NULL,
    bank_name               VARCHAR(100) NOT NULL,
    branch_name             VARCHAR(100),
    account_no              VARCHAR(30),
    ifsc_code               VARCHAR(11),
    upi_id                  VARCHAR(100),
    bank_account_type       VARCHAR(20) CHECK (bank_account_type IN
                            ('CC A/c','Current','Savings','OD A/c','Other')),
    opening_balance         NUMERIC(14,2) NOT NULL DEFAULT 0,
    opening_balance_type    CHAR(2) NOT NULL DEFAULT 'Dr' CHECK (opening_balance_type IN ('Dr','Cr')),
    bank_book_opening_date  DATE,
    last_reconciled_date    DATE,
    linked_ledger_id        INT NOT NULL UNIQUE REFERENCES acc_ledger(ledger_id),
    is_default              BOOLEAN NOT NULL DEFAULT FALSE,
    is_active             BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_company_bank_account UNIQUE (company_id, account_id)
);

CREATE TABLE tbl_payment_mode (
    mode_id             INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    mode_name           VARCHAR(60) NOT NULL,
    mode_type           VARCHAR(10) NOT NULL CHECK (mode_type IN ('CASH','BANK','UPI','CHEQUE','CREDIT')),
    linked_ledger_id    INT NOT NULL REFERENCES acc_ledger(ledger_id),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    display_order       INT NOT NULL DEFAULT 0,
    CONSTRAINT uq_payment_mode UNIQUE (company_id, mode_name),
    CONSTRAINT uq_payment_mode_company_id UNIQUE (company_id, mode_id)
);


-- ---------------------------------------------------------------------
-- 3. PARTIES
-- ---------------------------------------------------------------------
CREATE TABLE tbl_vendor_master (
    vendor_id           INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    vendor_name         VARCHAR(200) NOT NULL,
    vendor_code         VARCHAR(30),
    linked_ledger_id    INT NOT NULL UNIQUE REFERENCES acc_ledger(ledger_id),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_vendor_code UNIQUE (company_id, vendor_code)
);

CREATE TABLE tbl_vendor_details (
    details_id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    vendor_id           INT NOT NULL UNIQUE REFERENCES tbl_vendor_master(vendor_id) ON DELETE CASCADE,
    proprietor_name     VARCHAR(150),
    address             TEXT,
    city                VARCHAR(80),
    pin_code            VARCHAR(10),
    state_name          VARCHAR(60),
    state_code          VARCHAR(2),
    gstin_uin           VARCHAR(15),
    pan_no              VARCHAR(10),
    mobile_no           VARCHAR(30),
    email               VARCHAR(150),
    bank_name           VARCHAR(100),
    account_no          VARCHAR(30),
    ifsc_code           VARCHAR(11),
    upi_id              VARCHAR(100),
    credit_days         INT NOT NULL DEFAULT 0 CHECK (credit_days >= 0),
    photo_path          TEXT,
    icard_no            VARCHAR(30),
    icard_valid_till    DATE,
    opening_balance_note TEXT,
    party_group         VARCHAR(60) DEFAULT 'Sundry Creditors'
);

CREATE TABLE tbl_customer_master (
    customer_id         INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    customer_name       VARCHAR(200) NOT NULL,
    customer_code       VARCHAR(30),
    party_category      VARCHAR(20) NOT NULL DEFAULT 'CUSTOMER',
    linked_ledger_id    INT NOT NULL UNIQUE REFERENCES acc_ledger(ledger_id),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_customer_code UNIQUE (company_id, customer_code),
    CONSTRAINT ck_customer_party_category CHECK (
        party_category IN ('CUSTOMER','DISTRIBUTOR'))
);

CREATE TABLE tbl_customer_details (
    details_id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    customer_id         INT NOT NULL UNIQUE REFERENCES tbl_customer_master(customer_id) ON DELETE CASCADE,
    proprietor_name     VARCHAR(150),
    billing_address     TEXT,
    shipping_address    TEXT,
    city                VARCHAR(80),
    pin_code            VARCHAR(10),
    state_name          VARCHAR(60),
    state_code          VARCHAR(2),
    gstin_uin           VARCHAR(15),
    pan_no              VARCHAR(10),
    mobile_no           VARCHAR(30),
    email               VARCHAR(150),
    photo_path          TEXT,
    icard_no            VARCHAR(30),
    icard_valid_till    DATE,
    credit_limit        NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (credit_limit >= 0),
    credit_days         INT NOT NULL DEFAULT 0 CHECK (credit_days >= 0),
    opening_balance_note TEXT,
    party_group         VARCHAR(60) DEFAULT 'Sundry Debtors'
);


-- ---------------------------------------------------------------------
-- 4. ITEMS, FLEET, LOANS
-- ---------------------------------------------------------------------
CREATE TABLE tbl_item_master (
    item_id             INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    item_name           VARCHAR(200) NOT NULL,
    item_description    TEXT,
    category_name       VARCHAR(100),
    item_type           VARCHAR(20) NOT NULL DEFAULT 'PRODUCT',
    category_id         INT,
    subcategory_id      INT,
    hsn_sac_code        VARCHAR(10),
    primary_unit        VARCHAR(20) NOT NULL,
    secondary_unit      VARCHAR(20),
    conversion_factor   NUMERIC(14,4) CHECK (conversion_factor IS NULL OR conversion_factor > 0),
    stock_group_id      INT,
    alias               VARCHAR(200),
    alternate_unit      VARCHAR(20),
    alternate_conversion NUMERIC(14,4),
    opening_quantity    NUMERIC(14,3) NOT NULL DEFAULT 0,
    opening_rate        NUMERIC(14,2) NOT NULL DEFAULT 0,
    taxability          VARCHAR(20) NOT NULL DEFAULT 'TAXABLE'
                        CHECK (taxability IN ('TAXABLE','EXEMPT','NIL_RATED','NON_GST')),
    tax_rate_id         INT REFERENCES acc_tax_rate_master(tax_rate_id),
    purchase_rate       NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (purchase_rate >= 0),
    sale_rate           NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (sale_rate >= 0),
    standard_rate       NUMERIC(14,2),
    opening_value       NUMERIC(14,2) NOT NULL DEFAULT 0,
    gst_nature          VARCHAR(20) NOT NULL DEFAULT 'TAXABLE' CHECK (gst_nature IN ('TAXABLE','EXEMPT','NIL','NON_GST')),
    opening_stock       NUMERIC(14,3) NOT NULL DEFAULT 0,
    reorder_level       NUMERIC(14,3) NOT NULL DEFAULT 0,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_item_name UNIQUE (company_id, item_name),
    CONSTRAINT uq_item_company_id UNIQUE (company_id, item_id),
    CONSTRAINT ck_item_subcategory_needs_category CHECK (
        subcategory_id IS NULL OR category_id IS NOT NULL),
    CONSTRAINT ck_item_item_type CHECK (
        item_type IN ('PRODUCT','RAW_MATERIAL'))
);

CREATE TABLE tbl_vehicle_master (
    vehicle_id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    vehicle_no          VARCHAR(20) NOT NULL,
    vehicle_model       VARCHAR(100),
    owner_name          VARCHAR(150),
    insurance_expiry    DATE,
    permit_expiry       DATE,
    fitness_expiry      DATE,
    puc_expiry          DATE,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_vehicle_no UNIQUE (company_id, vehicle_no)
);

CREATE TABLE tbl_loanmaster (
    loan_id                 INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id              INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    vehicle_id              INT REFERENCES tbl_vehicle_master(vehicle_id),
    loan_name               VARCHAR(150) NOT NULL,
    lender_bank_name        VARCHAR(150),
    loan_account_no         VARCHAR(40),
    loan_type               VARCHAR(20) NOT NULL CHECK (loan_type IN ('CAR_LOAN','BUSINESS_LOAN')),
    principal_amount        NUMERIC(14,2) NOT NULL CHECK (principal_amount > 0),
    interest_rate           NUMERIC(6,3) NOT NULL CHECK (interest_rate >= 0),
    emi_amount              NUMERIC(14,2) NOT NULL CHECK (emi_amount > 0),
    total_installments      INT NOT NULL CHECK (total_installments > 0),
    paid_installments       INT NOT NULL DEFAULT 0 CHECK (paid_installments >= 0),
    outstanding_principal   NUMERIC(14,2) NOT NULL CHECK (outstanding_principal >= 0),
    start_date              DATE NOT NULL,
    next_emi_date           DATE,
    principal_ledger_id     INT NOT NULL UNIQUE REFERENCES acc_ledger(ledger_id),
    interest_ledger_id      INT NOT NULL REFERENCES acc_ledger(ledger_id),
    loan_status             VARCHAR(10) NOT NULL DEFAULT 'ACTIVE'
                            CHECK (loan_status IN ('ACTIVE','CLOSED')),
    created_at              TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT ck_loan_installments CHECK (paid_installments <= total_installments)
);


-- ---------------------------------------------------------------------
-- 5. SECURITY AND MENUS (before vouchers, which reference users)
-- ---------------------------------------------------------------------
CREATE TABLE tbl_user_master (
    user_id         INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    user_name       VARCHAR(60) NOT NULL,
    full_name       VARCHAR(150),
    user_role       VARCHAR(30) NOT NULL,
    branch_id       INT,
    user_type_id    INT,
    designation_id  INT,
    islock          BOOLEAN NOT NULL DEFAULT FALSE,
    user_rank       INT NOT NULL DEFAULT 0,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_user_name UNIQUE (company_id, user_name),
    CONSTRAINT uq_user_company_id UNIQUE (company_id, user_id)
);

CREATE TABLE pass_master (
    pass_id         INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    user_id         INT NOT NULL UNIQUE REFERENCES tbl_user_master(user_id) ON DELETE CASCADE,
    password_text   VARCHAR(100) NOT NULL,
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE tbl_manu (
    menu_id             INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    menu_name           VARCHAR(100) NOT NULL,
    menu_api_endpoint   VARCHAR(200),
    menu_icon           VARCHAR(60),
    manu_code           INT UNIQUE,
    menu_upper_code     INT NOT NULL DEFAULT 0 CHECK (menu_upper_code >= 0),
    display_order       INT NOT NULL DEFAULT 0,
    islock              BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_menu_code CHECK (
        (manu_code IS NOT NULL AND menu_upper_code = 0) OR
        (manu_code IS NULL AND menu_upper_code > 0))
);

CREATE TABLE tbl_company_portfolio (
        company_id      INT PRIMARY KEY REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
        content_json    JSONB NOT NULL CHECK (jsonb_typeof(content_json) = 'object'),
        updated_by      INT REFERENCES tbl_user_master(user_id) ON DELETE SET NULL,
        updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE tbl_user_accesstype_master (
    access_id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    user_id         INT NOT NULL REFERENCES tbl_user_master(user_id) ON DELETE CASCADE,
    menu_id         INT NOT NULL REFERENCES tbl_manu(menu_id) ON DELETE CASCADE,
    can_add         BOOLEAN NOT NULL DEFAULT FALSE,
    can_update      BOOLEAN NOT NULL DEFAULT FALSE,
    can_delete      BOOLEAN NOT NULL DEFAULT FALSE,
    can_export      BOOLEAN NOT NULL DEFAULT FALSE,
    can_approve     BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_access UNIQUE (company_id, user_id, menu_id)
);

CREATE TABLE tbl_menupermission (
    permission_id   INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    user_id         INT NOT NULL REFERENCES tbl_user_master(user_id) ON DELETE CASCADE,
    menu_id         INT NOT NULL REFERENCES tbl_manu(menu_id) ON DELETE CASCADE,
    can_view        BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_menu_perm UNIQUE (company_id, user_id, menu_id)
);


-- ---------------------------------------------------------------------
-- 6. VOUCHERS AND BILLING
-- ---------------------------------------------------------------------
CREATE TABLE tbl_voucher_master (
    voucher_id                  BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id                  INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode                       VARCHAR(20) NOT NULL,
    fy_id                       INT NOT NULL REFERENCES acc_financial_year(fy_id),
    voucher_no                  VARCHAR(40) NOT NULL,
    voucher_type                VARCHAR(20) NOT NULL CHECK (voucher_type IN
                                ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN',
                                 'RECEIPT','PAYMENT','CONTRA','JOURNAL','VEHICLE_TRIP','LOAN_EMI')),
    voucher_sub_type            VARCHAR(30) CHECK (voucher_sub_type IS NULL OR voucher_sub_type IN
                                ('TAX_INVOICE','BILL_OF_SUPPLY','DEBIT_NOTE','CREDIT_NOTE','OPENING')),
    voucher_date                DATE NOT NULL,
    voucher_status              VARCHAR(10) NOT NULL DEFAULT 'DRAFT'
                                CHECK (voucher_status IN ('DRAFT','POSTED','CANCELLED')),
    voucher_created_timestamp   TIMESTAMPTZ NOT NULL DEFAULT now(),
    party_type                  VARCHAR(10) NOT NULL DEFAULT 'NONE'
                                CHECK (party_type IN ('CUSTOMER','VENDOR','NONE')),
    customer_id                 INT REFERENCES tbl_customer_master(customer_id),
    vendor_id                   INT REFERENCES tbl_vendor_master(vendor_id),
    consignee_customer_id       INT REFERENCES tbl_customer_master(customer_id),
    payment_mode_id             INT REFERENCES tbl_payment_mode(mode_id),
    bank_account_id             INT REFERENCES acc_company_bank(account_id),
    vehicle_id                  INT REFERENCES tbl_vehicle_master(vehicle_id),
    loan_id                     INT REFERENCES tbl_loanmaster(loan_id),
    reference_no                VARCHAR(60),
    reference_date              DATE,
    place_of_supply             VARCHAR(60),
    original_voucher_id         BIGINT REFERENCES tbl_voucher_master(voucher_id),
    is_interstate               BOOLEAN NOT NULL DEFAULT FALSE,
    bill_pdf_path               TEXT,
    terms_of_payment            VARCHAR(100),
    terms_of_delivery           VARCHAR(200),
    carrier_agent               VARCHAR(150),
    bill_of_lading_no           VARCHAR(40),
    bill_of_lading_date         DATE,
    party_name_on_bill          VARCHAR(200),
    order_date                  DATE,
    dispatch_date               DATE,
    bank_allocation_name        VARCHAR(100),
    instrument_type             VARCHAR(20)
                                CHECK (instrument_type IS NULL OR instrument_type IN
                                    ('CHEQUE','UPI','NEFT','RTGS','OTHER')),
    cheque_no                   VARCHAR(30),
    cheque_date                 DATE,
    upi_transaction_ref         VARCHAR(60),
    consignee_name              VARCHAR(200),
    consignee_address           TEXT,
    consignee_gstin             VARCHAR(15),
    consignee_pan               VARCHAR(10),
    consignee_state             VARCHAR(60),
    eway_bill_required          BOOLEAN NOT NULL DEFAULT FALSE,
    taxable_amount              NUMERIC(14,2) NOT NULL DEFAULT 0,
    cgst_amount                 NUMERIC(14,2) NOT NULL DEFAULT 0,
    sgst_amount                 NUMERIC(14,2) NOT NULL DEFAULT 0,
    igst_amount                 NUMERIC(14,2) NOT NULL DEFAULT 0,
    round_off_amount            NUMERIC(6,2)  NOT NULL DEFAULT 0,
    transaction_amount          NUMERIC(14,2) NOT NULL DEFAULT 0,
    paid_amount                 NUMERIC(14,2) NOT NULL DEFAULT 0,
    balance_due                 NUMERIC(14,2) NOT NULL DEFAULT 0,
    payment_status              VARCHAR(10) NOT NULL DEFAULT 'UNPAID'
                                CHECK (payment_status IN ('PAID','PARTIAL','UNPAID')),
    amount_in_words             TEXT,
    narration                   TEXT,
    remarks                     TEXT,
    created_by                  INT REFERENCES tbl_user_master(user_id),
    updated_by                  INT REFERENCES tbl_user_master(user_id),
    updated_at                  TIMESTAMPTZ,
    CONSTRAINT uq_voucher_no UNIQUE (company_id, fy_id, voucher_type, voucher_no),
    CONSTRAINT uq_voucher_company_id UNIQUE (company_id, voucher_id),
    CONSTRAINT ck_voucher_party CHECK (
        (party_type = 'CUSTOMER' AND customer_id IS NOT NULL) OR
        (party_type = 'VENDOR'   AND vendor_id   IS NOT NULL) OR
        (party_type = 'NONE')),
    CONSTRAINT ck_voucher_amounts CHECK (transaction_amount >= 0 AND taxable_amount >= 0),
    CONSTRAINT ck_voucher_payment_amounts CHECK (
        paid_amount >= 0 AND balance_due >= 0 AND paid_amount + balance_due = transaction_amount)
);

CREATE TABLE tbl_voucher_item_details (
    line_id             BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    voucher_id          BIGINT NOT NULL REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    item_id             INT NOT NULL REFERENCES tbl_item_master(item_id),
    sort_order          INT NOT NULL DEFAULT 1,
    qty_primary         NUMERIC(14,3) NOT NULL CHECK (qty_primary > 0),
    qty_secondary       NUMERIC(14,3),
    alt_quantity        NUMERIC(14,3),
    godown_id           INT,
    gross_weight        NUMERIC(14,3),
    gross_weight_unit   VARCHAR(20),
    rate                NUMERIC(14,2) NOT NULL CHECK (rate >= 0),
    per_unit            VARCHAR(20),
    discount_amount     NUMERIC(14,2) NOT NULL DEFAULT 0,
    discount_percent    NUMERIC(5,2) NOT NULL DEFAULT 0 CHECK (discount_percent BETWEEN 0 AND 100),
    hsn_sac_code        VARCHAR(10),
    gst_rate            NUMERIC(5,2),
    taxable_value       NUMERIC(14,2) NOT NULL DEFAULT 0,
    cgst_rate           NUMERIC(5,2) NOT NULL DEFAULT 0,
    cgst_amount         NUMERIC(14,2) NOT NULL DEFAULT 0,
    sgst_rate           NUMERIC(5,2) NOT NULL DEFAULT 0,
    sgst_amount         NUMERIC(14,2) NOT NULL DEFAULT 0,
    igst_rate           NUMERIC(5,2) NOT NULL DEFAULT 0,
    igst_amount         NUMERIC(14,2) NOT NULL DEFAULT 0,
    gst_nature          VARCHAR(20) NOT NULL DEFAULT 'TAXABLE'
                        CHECK (gst_nature IN ('TAXABLE','EXEMPT','NIL','NON_GST')),
    line_total          NUMERIC(14,2) NOT NULL DEFAULT 0,
    CONSTRAINT uq_voucher_line UNIQUE (voucher_id, sort_order),
    CONSTRAINT fk_voucher_item_godown_company
        FOREIGN KEY (company_id, godown_id)
        REFERENCES tbl_godown_master(company_id, godown_id)
);

CREATE TABLE tbl_voucher_payment_split (
    split_id        BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    voucher_id      BIGINT NOT NULL,
    payment_mode_id INT NOT NULL,
    bank_account_id INT,
    amount          NUMERIC(14,2) NOT NULL CHECK (amount > 0),
    reference_no    VARCHAR(80),
    payment_date    DATE NOT NULL,
    remarks         TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_payment_split_voucher
        FOREIGN KEY (company_id, voucher_id)
        REFERENCES tbl_voucher_master(company_id, voucher_id) ON DELETE CASCADE,
    CONSTRAINT fk_payment_split_mode
        FOREIGN KEY (company_id, payment_mode_id)
        REFERENCES tbl_payment_mode(company_id, mode_id),
    CONSTRAINT fk_payment_split_bank
        FOREIGN KEY (company_id, bank_account_id)
        REFERENCES acc_company_bank(company_id, account_id)
);

CREATE TABLE tbl_voucher_settlement (
    settlement_id      BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id         INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    payment_voucher_id BIGINT NOT NULL,
    bill_voucher_id    BIGINT NOT NULL,
    settled_amount     NUMERIC(14,2) NOT NULL CHECK (settled_amount > 0),
    settlement_date    DATE NOT NULL,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_settlement_payment_voucher
        FOREIGN KEY (company_id, payment_voucher_id)
        REFERENCES tbl_voucher_master(company_id, voucher_id) ON DELETE CASCADE,
    CONSTRAINT fk_settlement_bill_voucher
        FOREIGN KEY (company_id, bill_voucher_id)
        REFERENCES tbl_voucher_master(company_id, voucher_id) ON DELETE CASCADE,
    CONSTRAINT ck_settlement_distinct_vouchers CHECK (payment_voucher_id <> bill_voucher_id)
);

CREATE INDEX ix_voucher_settlement_bill
    ON tbl_voucher_settlement (company_id, bill_voucher_id, settlement_date);

CREATE TABLE tbl_bill_dispatch_eway (
    dispatch_id                 INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id                  INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    voucher_id                  BIGINT NOT NULL UNIQUE
                                REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    buyers_order_no             VARCHAR(40),
    buyers_order_date           DATE,
    delivery_note_no            VARCHAR(40),
    delivery_note_date          DATE,
    dispatch_doc_no             VARCHAR(40),
    dispatched_through          VARCHAR(40),
    lr_rr_no                    VARCHAR(40),
    lr_rr_date                  DATE,
    destination                 VARCHAR(100),
    motor_vehicle_no            VARCHAR(20),
    dispatch_remarks            TEXT,
    bill_details_text           VARCHAR(100),
    eway_bill_no                VARCHAR(12) UNIQUE,
    eway_doc_no                 VARCHAR(80),
    eway_mode_code              SMALLINT CHECK (eway_mode_code BETWEEN 1 AND 4),
    eway_generated_at           TIMESTAMP,
    eway_generated_by_gstin     VARCHAR(15),
    approx_distance_km          INT CHECK (approx_distance_km >= 0),
    eway_valid_upto             TIMESTAMP,
    supply_type                 VARCHAR(20) CHECK (supply_type IN ('Outward-Supply','Inward-Supply')),
    transaction_type            VARCHAR(20) NOT NULL DEFAULT 'Regular',
    dispatch_from_addr          TEXT,
    ship_to_addr                TEXT,
    transporter_id              VARCHAR(20),
    transporter_name            VARCHAR(150),
    transporter_doc_no          VARCHAR(40),
    transporter_doc_date        DATE,
    eway_vehicle_no             VARCHAR(20),
    from_place                  VARCHAR(100),
    cewb_no                     VARCHAR(40),
    eway_qr_image               BYTEA
);

CREATE TABLE tbl_stock_tran (
    stock_tran_id       BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode               VARCHAR(20) NOT NULL,
    item_id             INT NOT NULL REFERENCES tbl_item_master(item_id),
    voucher_id          BIGINT REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    line_id             BIGINT REFERENCES tbl_voucher_item_details(line_id) ON DELETE CASCADE,
    stock_entry_line_id BIGINT,
    tran_date           DATE NOT NULL,
    tran_type           VARCHAR(10) NOT NULL CHECK (tran_type IN ('OPENING','IN','OUT','ADJUST')),
    qty                 NUMERIC(14,3) NOT NULL,
    secondary_qty       NUMERIC(14,3),
    rate                NUMERIC(14,2) CHECK (rate IS NULL OR rate >= 0),
    CONSTRAINT ck_stock_qty_sign CHECK (
        (tran_type = 'IN' AND qty > 0) OR
        (tran_type = 'OUT' AND qty < 0) OR
        (tran_type IN ('OPENING','ADJUST')))
);

CREATE TABLE wacc_tran (
    tran_id             BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    voucher_id          BIGINT NOT NULL REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    tran_line_no        INT NOT NULL DEFAULT 1,
    tran_date           DATE NOT NULL,
    ledger_id           INT NOT NULL REFERENCES acc_ledger(ledger_id),
    ledger_group_id     INT NOT NULL REFERENCES acc_account_group(group_id),
    dr_cr               CHAR(2) NOT NULL CHECK (dr_cr IN ('Dr','Cr')),
    amount              NUMERIC(14,2) NOT NULL CHECK (amount > 0),
    category_tag        VARCHAR(60),
    cost_center_id      INT REFERENCES acc_cost_center(cost_center_id),
    vehicle_id          INT REFERENCES tbl_vehicle_master(vehicle_id),
    reference_type      VARCHAR(20) CHECK (reference_type IS NULL OR reference_type IN
                        ('VOUCHER_LINE','EMI','TRIP','EXPENSE','OPENING')),
    reference_id        BIGINT,
    narration           TEXT,
    CONSTRAINT uq_wacc_line UNIQUE (voucher_id, tran_line_no)
);

CREATE TABLE tbl_vehicle_trip (
    trip_id             BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode               VARCHAR(20) NOT NULL,
    vehicle_id          INT NOT NULL REFERENCES tbl_vehicle_master(vehicle_id),
    voucher_id          BIGINT UNIQUE REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    trip_date           DATE NOT NULL,
    from_location       VARCHAR(150),
    to_location         VARCHAR(150),
    customer_id         INT REFERENCES tbl_customer_master(customer_id),
    trip_amount         NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (trip_amount >= 0),
    remarks             TEXT
);

CREATE TABLE tbl_vehicle_expense (
    expense_id          BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode               VARCHAR(20) NOT NULL,
    vehicle_id          INT NOT NULL REFERENCES tbl_vehicle_master(vehicle_id),
    voucher_id          BIGINT UNIQUE REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    expense_date        DATE NOT NULL,
    expense_type        VARCHAR(20) NOT NULL CHECK (expense_type IN
                        ('FUEL','MAINTENANCE','INSURANCE','PERMIT','DRIVER','PUC','FITNESS','OTHER')),
    amount              NUMERIC(14,2) NOT NULL CHECK (amount > 0),
    remarks             TEXT
);

CREATE TABLE tbl_emipartpayment_master (
    emi_payment_id      BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode               VARCHAR(20) NOT NULL,
    loan_id             INT NOT NULL REFERENCES tbl_loanmaster(loan_id),
    voucher_id          BIGINT NOT NULL UNIQUE REFERENCES tbl_voucher_master(voucher_id) ON DELETE CASCADE,
    installment_no      INT NOT NULL CHECK (installment_no > 0),
    payment_date        DATE NOT NULL,
    paid_amount         NUMERIC(14,2) NOT NULL CHECK (paid_amount > 0),
    principal_paid      NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (principal_paid >= 0),
    interest_paid       NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (interest_paid >= 0),
    penalty_amount      NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (penalty_amount >= 0),
    remaining_principal NUMERIC(14,2) NOT NULL CHECK (remaining_principal >= 0),
    payment_mode_id     INT REFERENCES tbl_payment_mode(mode_id),
    reference_no        VARCHAR(60),
    remarks             TEXT,
    CONSTRAINT uq_emi_installment UNIQUE (loan_id, installment_no),
    CONSTRAINT ck_emi_split CHECK (paid_amount = principal_paid + interest_paid + penalty_amount)
);

CREATE TABLE tbl_bank_reconciliation (
    recon_id            BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode               VARCHAR(20) NOT NULL,
    bank_account_id     INT NOT NULL REFERENCES acc_company_bank(account_id),
    statement_date      DATE NOT NULL,
    statement_ref       VARCHAR(80),
    statement_amount    NUMERIC(14,2) NOT NULL,
    statement_drcr      CHAR(2) NOT NULL CHECK (statement_drcr IN ('Dr','Cr')),
    matched_tran_id     BIGINT UNIQUE REFERENCES wacc_tran(tran_id),
    reconciled_on       DATE,
    remarks             TEXT
);

-- ---------------------------------------------------------------------
-- 7. ADMIN AND ITEM MASTER EXTENSIONS
-- ---------------------------------------------------------------------
CREATE TABLE tbl_branch_master (
    branch_id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    branch_name     VARCHAR(120) NOT NULL,
    address         TEXT,
    phone           VARCHAR(30),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_branch_name UNIQUE (company_id, branch_name),
    CONSTRAINT uq_branch_company_id UNIQUE (company_id, branch_id),
    CONSTRAINT uq_branch_company_bcode UNIQUE (company_id, bcode)
);

ALTER TABLE tbl_voucher_master
    ADD CONSTRAINT fk_voucher_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE acc_ledger
    ADD CONSTRAINT fk_ledger_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE acc_company_bank
    ADD CONSTRAINT fk_company_bank_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE tbl_stock_tran
    ADD CONSTRAINT fk_stock_tran_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE wacc_tran
    ADD COLUMN bcode VARCHAR(20) NOT NULL,
    ADD CONSTRAINT fk_wacc_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE tbl_vehicle_trip
    ADD CONSTRAINT fk_vehicle_trip_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE tbl_vehicle_expense
    ADD CONSTRAINT fk_vehicle_expense_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE tbl_emipartpayment_master
    ADD CONSTRAINT fk_emi_payment_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
ALTER TABLE tbl_bank_reconciliation
    ADD CONSTRAINT fk_bank_reconciliation_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode);
CREATE TABLE tbl_user_type_master (
    user_type_id    INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    type_name       VARCHAR(80) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_user_type_name UNIQUE (company_id, type_name),
    CONSTRAINT uq_user_type_company_id UNIQUE (company_id, user_type_id)
);

CREATE TABLE tbl_user_type_menupermission (
    permission_id   INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL,
    user_type_id    INT NOT NULL,
    menu_id         INT NOT NULL REFERENCES tbl_manu(menu_id) ON DELETE CASCADE,
    can_view        BOOLEAN NOT NULL DEFAULT FALSE,
    can_add         BOOLEAN NOT NULL DEFAULT FALSE,
    can_update      BOOLEAN NOT NULL DEFAULT FALSE,
    can_delete      BOOLEAN NOT NULL DEFAULT FALSE,
    can_export      BOOLEAN NOT NULL DEFAULT FALSE,
    can_approve     BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_user_type_menupermission
        UNIQUE (company_id, user_type_id, menu_id),
    CONSTRAINT fk_user_type_menupermission_type
        FOREIGN KEY (company_id, user_type_id)
        REFERENCES tbl_user_type_master(company_id, user_type_id) ON DELETE CASCADE
);

CREATE TABLE tbl_designation_master (
    designation_id      INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    designation_name    VARCHAR(100) NOT NULL,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_designation_name UNIQUE (company_id, designation_name),
    CONSTRAINT uq_designation_company_id UNIQUE (company_id, designation_id)
);

ALTER TABLE tbl_user_master
    ADD CONSTRAINT fk_user_branch_company
        FOREIGN KEY (company_id, branch_id)
        REFERENCES tbl_branch_master(company_id, branch_id),
    ADD CONSTRAINT fk_user_type_company
        FOREIGN KEY (company_id, user_type_id)
        REFERENCES tbl_user_type_master(company_id, user_type_id),
    ADD CONSTRAINT fk_user_designation_company
        FOREIGN KEY (company_id, designation_id)
        REFERENCES tbl_designation_master(company_id, designation_id);

CREATE TABLE tbl_item_category (
    category_id     INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    category_name   VARCHAR(100) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_item_category_name UNIQUE (company_id, category_name),
    CONSTRAINT uq_item_category_company_id UNIQUE (company_id, category_id)
);

CREATE TABLE tbl_item_subcategory (
    subcategory_id      INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    category_id         INT NOT NULL,
    subcategory_name    VARCHAR(100) NOT NULL,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT fk_subcategory_category
        FOREIGN KEY (company_id, category_id)
        REFERENCES tbl_item_category(company_id, category_id),
    CONSTRAINT uq_item_subcategory_name UNIQUE (company_id, category_id, subcategory_name),
    CONSTRAINT uq_item_subcategory_company_ids
        UNIQUE (company_id, category_id, subcategory_id)
);

ALTER TABLE tbl_item_master
    ADD CONSTRAINT fk_item_category_company
        FOREIGN KEY (company_id, category_id)
        REFERENCES tbl_item_category(company_id, category_id),
    ADD CONSTRAINT fk_item_stock_group_company
        FOREIGN KEY (company_id, stock_group_id)
        REFERENCES tbl_item_category(company_id, category_id),
    ADD CONSTRAINT fk_item_subcategory_company
        FOREIGN KEY (company_id, category_id, subcategory_id)
        REFERENCES tbl_item_subcategory(company_id, category_id, subcategory_id);

CREATE TABLE tbl_product_raw_material_map (
    map_id              BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    product_item_id     INT NOT NULL,
    raw_item_id         INT NOT NULL,
    qty_per_unit        NUMERIC(14,3) NOT NULL CHECK (qty_per_unit > 0),
    created_by          INT REFERENCES tbl_user_master(user_id),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_map_product_company
        FOREIGN KEY (company_id, product_item_id)
        REFERENCES tbl_item_master(company_id, item_id),
    CONSTRAINT fk_map_raw_company
        FOREIGN KEY (company_id, raw_item_id)
        REFERENCES tbl_item_master(company_id, item_id),
    CONSTRAINT ck_map_product_differs_from_raw CHECK (product_item_id <> raw_item_id),
    CONSTRAINT uq_product_raw_item UNIQUE (product_item_id, raw_item_id)
);

CREATE TABLE tbl_company_jar_stock (
    jar_stock_id    BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    item_id         INT NOT NULL,
    tran_date       DATE NOT NULL,
    qty_in          NUMERIC(14,3) NOT NULL DEFAULT 0 CHECK (qty_in >= 0),
    qty_out         NUMERIC(14,3) NOT NULL DEFAULT 0 CHECK (qty_out >= 0),
    remarks         TEXT,
    created_by      INT REFERENCES tbl_user_master(user_id),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_jar_stock_item_company
        FOREIGN KEY (company_id, item_id)
        REFERENCES tbl_item_master(company_id, item_id),
    CONSTRAINT fk_jar_stock_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode),
    CONSTRAINT ck_jar_stock_one_direction CHECK (
        (qty_in > 0 AND qty_out = 0) OR (qty_out > 0 AND qty_in = 0))
);

-- ---------------------------------------------------------------------
-- 8. PARTNERS
-- ---------------------------------------------------------------------
CREATE TABLE tbl_partner_master (
    partner_id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    partner_code        VARCHAR(30) NOT NULL,
    partner_name        VARCHAR(200) NOT NULL,
    father_name         VARCHAR(150),
    address             TEXT,
    mobile_no           VARCHAR(30),
    email               VARCHAR(150),
    photo_path          TEXT,
    icard_no            VARCHAR(30),
    icard_valid_till    DATE,
    linked_ledger_id    INT NOT NULL UNIQUE REFERENCES acc_ledger(ledger_id),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_partner_code UNIQUE (company_id, partner_code),
    CONSTRAINT uq_partner_company_id UNIQUE (company_id, partner_id)
);

CREATE TABLE tbl_partner_investment (
    investment_id       BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode               VARCHAR(20) NOT NULL,
    partner_id          INT NOT NULL,
    investment_date     DATE NOT NULL,
    amount              NUMERIC(14,2) NOT NULL CHECK (amount > 0),
    bank_account_id     INT,
    payment_mode_id     INT,
    voucher_id          BIGINT,
    remarks             TEXT,
    created_by          INT REFERENCES tbl_user_master(user_id),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_investment_partner_company
        FOREIGN KEY (company_id, partner_id)
        REFERENCES tbl_partner_master(company_id, partner_id),
    CONSTRAINT fk_investment_bank_company
        FOREIGN KEY (company_id, bank_account_id)
        REFERENCES acc_company_bank(company_id, account_id),
    CONSTRAINT fk_investment_mode_company
        FOREIGN KEY (company_id, payment_mode_id)
        REFERENCES tbl_payment_mode(company_id, mode_id),
    CONSTRAINT fk_investment_voucher_company
        FOREIGN KEY (company_id, voucher_id)
        REFERENCES tbl_voucher_master(company_id, voucher_id),
    CONSTRAINT fk_partner_investment_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode),
    CONSTRAINT uq_investment_voucher UNIQUE (voucher_id)
);

-- ---------------------------------------------------------------------
-- 9. STOCK ENTRIES
-- ---------------------------------------------------------------------
CREATE TABLE tbl_stock_entry (
    stock_entry_id  BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    entry_no        VARCHAR(40) NOT NULL,
    entry_date      DATE NOT NULL,
    entry_type      VARCHAR(3) NOT NULL CHECK (entry_type IN ('IN','OUT')),
    reason          VARCHAR(100),
    remarks         TEXT,
    created_by      INT NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_stock_entry_no UNIQUE (company_id, entry_no),
    CONSTRAINT uq_stock_entry_company_id UNIQUE (company_id, stock_entry_id),
    CONSTRAINT fk_stock_entry_created_by
        FOREIGN KEY (company_id, created_by)
        REFERENCES tbl_user_master(company_id, user_id),
    CONSTRAINT fk_stock_entry_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode)
);

CREATE TABLE tbl_stock_entry_line (
    line_id         BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    stock_entry_id  BIGINT NOT NULL,
    item_id         INT NOT NULL,
    qty             NUMERIC(14,3) NOT NULL CHECK (qty > 0),
    rate            NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (rate >= 0),
    CONSTRAINT uq_stock_entry_line UNIQUE (stock_entry_id, item_id),
    CONSTRAINT fk_stock_entry_line_entry_company
        FOREIGN KEY (company_id, stock_entry_id)
        REFERENCES tbl_stock_entry(company_id, stock_entry_id) ON DELETE CASCADE,
    CONSTRAINT fk_stock_entry_line_item_company
        FOREIGN KEY (company_id, item_id)
        REFERENCES tbl_item_master(company_id, item_id)
);

ALTER TABLE tbl_stock_tran
    ADD CONSTRAINT fk_stock_tran_entry_line
        FOREIGN KEY (stock_entry_line_id)
        REFERENCES tbl_stock_entry_line(line_id) ON DELETE CASCADE;

-- ---------------------------------------------------------------------
-- 10. HUMAN RESOURCES
-- ---------------------------------------------------------------------
CREATE TABLE tbl_department_master (
    department_id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    department_name     VARCHAR(100) NOT NULL,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_department_name UNIQUE (company_id, department_name),
    CONSTRAINT uq_department_company_id UNIQUE (company_id, department_id)
);

CREATE TABLE tbl_employee_master (
    employee_id         INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id          INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    employee_code       VARCHAR(30) NOT NULL,
    full_name           VARCHAR(200) NOT NULL,
    father_name         VARCHAR(150),
    date_of_birth       DATE,
    gender              VARCHAR(20),
    mobile_no           VARCHAR(30),
    email               VARCHAR(150),
    address             TEXT,
    joining_date        DATE NOT NULL,
    department_id       INT NOT NULL,
    designation_id      INT,
    branch_id           INT,
    photo_path          TEXT,
    icard_no            VARCHAR(30),
    bank_name           VARCHAR(100),
    bank_account_no     VARCHAR(40),
    ifsc_code           VARCHAR(11),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_employee_code UNIQUE (company_id, employee_code),
    CONSTRAINT uq_employee_company_id UNIQUE (company_id, employee_id),
    CONSTRAINT fk_employee_department_company
        FOREIGN KEY (company_id, department_id)
        REFERENCES tbl_department_master(company_id, department_id),
    CONSTRAINT fk_employee_designation_company
        FOREIGN KEY (company_id, designation_id)
        REFERENCES tbl_designation_master(company_id, designation_id),
    CONSTRAINT fk_employee_branch_company
        FOREIGN KEY (company_id, branch_id)
        REFERENCES tbl_branch_master(company_id, branch_id)
);

CREATE TABLE tbl_employee_salary (
    salary_id       BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    employee_id     INT NOT NULL,
    effective_from  DATE NOT NULL,
    basic_salary    NUMERIC(14,2) NOT NULL CHECK (basic_salary >= 0),
    hra             NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (hra >= 0),
    allowance       NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (allowance >= 0),
    deduction       NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (deduction >= 0),
    gross_salary    NUMERIC(14,2) NOT NULL CHECK (gross_salary >= 0),
    created_by      INT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_employee_salary_effective UNIQUE (employee_id, effective_from),
    CONSTRAINT fk_employee_salary_company
        FOREIGN KEY (company_id, employee_id)
        REFERENCES tbl_employee_master(company_id, employee_id),
    CONSTRAINT fk_employee_salary_created_by
        FOREIGN KEY (company_id, created_by)
        REFERENCES tbl_user_master(company_id, user_id),
    CONSTRAINT fk_employee_salary_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode),
    CONSTRAINT ck_employee_salary_gross CHECK (
        gross_salary = basic_salary + hra + allowance),
    CONSTRAINT ck_employee_salary_deduction CHECK (deduction <= gross_salary)
);

CREATE TABLE tbl_attendance_punch (
    punch_id        BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    employee_id     INT NOT NULL,
    punch_date      DATE NOT NULL,
    punch_time      TIME NOT NULL,
    punch_type      VARCHAR(3) NOT NULL CHECK (punch_type IN ('IN','OUT')),
    source          VARCHAR(30),
    created_by      INT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_attendance_punch_employee_company
        FOREIGN KEY (company_id, employee_id)
        REFERENCES tbl_employee_master(company_id, employee_id),
    CONSTRAINT fk_attendance_punch_user_company
        FOREIGN KEY (company_id, created_by)
        REFERENCES tbl_user_master(company_id, user_id),
    CONSTRAINT fk_attendance_punch_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode)
);

CREATE TABLE tbl_attendance_daily (
    attendance_id   BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    employee_id     INT NOT NULL,
    att_date        DATE NOT NULL,
    status          VARCHAR(10) NOT NULL CHECK (
        status IN ('PRESENT','ABSENT','LEAVE','HOLIDAY','HALF_DAY')),
    in_time         TIME,
    out_time        TIME,
    worked_minutes  INT NOT NULL DEFAULT 0 CHECK (worked_minutes >= 0),
    remarks         TEXT,
    created_by      INT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_employee_attendance_date UNIQUE (employee_id, att_date),
    CONSTRAINT fk_attendance_daily_employee_company
        FOREIGN KEY (company_id, employee_id)
        REFERENCES tbl_employee_master(company_id, employee_id),
    CONSTRAINT fk_attendance_daily_user_company
        FOREIGN KEY (company_id, created_by)
        REFERENCES tbl_user_master(company_id, user_id),
    CONSTRAINT fk_attendance_daily_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode)
);

CREATE TABLE tbl_salary_slip (
    slip_id          BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id       INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode            VARCHAR(20) NOT NULL,
    employee_id      INT NOT NULL,
    period_month     DATE NOT NULL CHECK (EXTRACT(DAY FROM period_month) = 1),
    days_present     NUMERIC(5,2) NOT NULL DEFAULT 0 CHECK (days_present >= 0),
    gross_salary     NUMERIC(14,2) NOT NULL CHECK (gross_salary >= 0),
    deductions       NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (deductions >= 0),
    net_salary       NUMERIC(14,2) NOT NULL CHECK (net_salary >= 0),
    status           VARCHAR(10) NOT NULL DEFAULT 'GENERATED'
                     CHECK (status IN ('GENERATED','PAID')),
    generated_by     INT,
    created_at       TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_employee_salary_slip UNIQUE (employee_id, period_month),
    CONSTRAINT uq_salary_slip_company_id UNIQUE (company_id, slip_id),
    CONSTRAINT fk_salary_slip_employee_company
        FOREIGN KEY (company_id, employee_id)
        REFERENCES tbl_employee_master(company_id, employee_id),
    CONSTRAINT fk_salary_slip_user_company
        FOREIGN KEY (company_id, generated_by)
        REFERENCES tbl_user_master(company_id, user_id),
    CONSTRAINT fk_salary_slip_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode),
    CONSTRAINT ck_salary_slip_net CHECK (net_salary = gross_salary - deductions)
);

CREATE TABLE tbl_salary_payment (
    payment_id       BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id       INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode            VARCHAR(20) NOT NULL,
    slip_id          BIGINT NOT NULL UNIQUE,
    payment_date     DATE NOT NULL,
    amount           NUMERIC(14,2) NOT NULL CHECK (amount > 0),
    bank_account_id  INT,
    payment_mode_id  INT NOT NULL,
    voucher_id       BIGINT NOT NULL UNIQUE,
    created_by       INT,
    created_at       TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_salary_payment_slip_company
        FOREIGN KEY (company_id, slip_id)
        REFERENCES tbl_salary_slip(company_id, slip_id),
    CONSTRAINT fk_salary_payment_bank_company
        FOREIGN KEY (company_id, bank_account_id)
        REFERENCES acc_company_bank(company_id, account_id),
    CONSTRAINT fk_salary_payment_mode_company
        FOREIGN KEY (company_id, payment_mode_id)
        REFERENCES tbl_payment_mode(company_id, mode_id),
    CONSTRAINT fk_salary_payment_voucher_company
        FOREIGN KEY (company_id, voucher_id)
        REFERENCES tbl_voucher_master(company_id, voucher_id),
    CONSTRAINT fk_salary_payment_user_company
        FOREIGN KEY (company_id, created_by)
        REFERENCES tbl_user_master(company_id, user_id),
    CONSTRAINT fk_salary_payment_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode)
);

CREATE INDEX ix_stock_entry_company_date_type
    ON tbl_stock_entry (company_id, entry_date, entry_type);
CREATE INDEX ix_voucher_company_bcode ON tbl_voucher_master (company_id, bcode);
CREATE INDEX ix_ledger_company_bcode ON acc_ledger (company_id, bcode);
CREATE INDEX ix_company_bank_company_bcode ON acc_company_bank (company_id, bcode);
CREATE INDEX ix_stock_tran_company_bcode ON tbl_stock_tran (company_id, bcode);
CREATE INDEX ix_wacc_company_bcode ON wacc_tran (company_id, bcode);
CREATE INDEX ix_vehicle_trip_company_bcode ON tbl_vehicle_trip (company_id, bcode);
CREATE INDEX ix_vehicle_expense_company_bcode ON tbl_vehicle_expense (company_id, bcode);
CREATE INDEX ix_emi_payment_company_bcode ON tbl_emipartpayment_master (company_id, bcode);
CREATE INDEX ix_bank_reconciliation_company_bcode ON tbl_bank_reconciliation (company_id, bcode);
CREATE INDEX ix_stock_entry_company_bcode ON tbl_stock_entry (company_id, bcode);
CREATE INDEX ix_jar_stock_company_bcode ON tbl_company_jar_stock (company_id, bcode);
CREATE INDEX ix_partner_investment_company_bcode ON tbl_partner_investment (company_id, bcode);
CREATE INDEX ix_employee_salary_company_bcode ON tbl_employee_salary (company_id, bcode);
CREATE INDEX ix_attendance_punch_company_bcode ON tbl_attendance_punch (company_id, bcode);
CREATE INDEX ix_attendance_daily_company_bcode ON tbl_attendance_daily (company_id, bcode);
CREATE INDEX ix_salary_slip_company_bcode ON tbl_salary_slip (company_id, bcode);
CREATE INDEX ix_salary_payment_company_bcode ON tbl_salary_payment (company_id, bcode);
CREATE INDEX ix_stock_entry_line_entry ON tbl_stock_entry_line (stock_entry_id);
CREATE INDEX ix_jar_stock_company_item_date
    ON tbl_company_jar_stock (company_id, item_id, tran_date);
CREATE INDEX ix_employee_company_active
    ON tbl_employee_master (company_id, is_active, full_name);
CREATE INDEX ix_attendance_company_date
    ON tbl_attendance_daily (company_id, att_date, employee_id);
CREATE INDEX ix_attendance_punch_employee_date
    ON tbl_attendance_punch (company_id, employee_id, punch_date);
CREATE INDEX ix_salary_slip_company_month
    ON tbl_salary_slip (company_id, period_month, status);
CREATE INDEX ix_partner_investment_company_date
    ON tbl_partner_investment (company_id, investment_date, partner_id);


-- ---------------------------------------------------------------------
-- 11. AUDIT (append only)
-- ---------------------------------------------------------------------
CREATE TABLE tbl_audit_log (
    audit_id        BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    table_name      VARCHAR(80) NOT NULL,
    record_id       TEXT NOT NULL,
    operation_type  VARCHAR(6) NOT NULL CHECK (operation_type IN ('INSERT','UPDATE','DELETE')),
    old_data        JSONB,
    new_data        JSONB,
    user_id         INT REFERENCES tbl_user_master(user_id) ON DELETE SET NULL,
    ip_address      INET,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);


-- ---------------------------------------------------------------------
-- 8. INDEXES
-- ---------------------------------------------------------------------

-- Vouchers
CREATE INDEX ix_voucher_company_fy_type_date
    ON tbl_voucher_master (company_id, fy_id, voucher_type, voucher_date);
CREATE INDEX ix_voucher_posted_date
    ON tbl_voucher_master (company_id, voucher_date) WHERE voucher_status = 'POSTED';
CREATE INDEX ix_voucher_customer_date
    ON tbl_voucher_master (customer_id, voucher_date) WHERE customer_id IS NOT NULL;
CREATE INDEX ix_voucher_vendor_date
    ON tbl_voucher_master (vendor_id, voucher_date) WHERE vendor_id IS NOT NULL;
CREATE INDEX ix_voucher_vehicle_date
    ON tbl_voucher_master (company_id, vehicle_id, voucher_date) WHERE vehicle_id IS NOT NULL;
CREATE INDEX ix_voucher_loan
    ON tbl_voucher_master (loan_id) WHERE loan_id IS NOT NULL;

-- Voucher lines
CREATE INDEX ix_voucher_line_voucher ON tbl_voucher_item_details (voucher_id);
CREATE INDEX ix_voucher_line_item    ON tbl_voucher_item_details (item_id, voucher_id);

-- Postings (trial balance, ledger, day book, category reports)
CREATE INDEX ix_wacc_company_date_ledger
    ON wacc_tran (company_id, tran_date, ledger_id) INCLUDE (dr_cr, amount);
CREATE INDEX ix_wacc_company_ledger_date
    ON wacc_tran (company_id, ledger_id, tran_date) INCLUDE (dr_cr, amount);
CREATE INDEX ix_wacc_group_date
    ON wacc_tran (company_id, ledger_group_id, tran_date) INCLUDE (dr_cr, amount);
CREATE INDEX ix_wacc_category_date
    ON wacc_tran (company_id, category_tag, tran_date) WHERE category_tag IS NOT NULL;
CREATE INDEX ix_wacc_cost_center_date
    ON wacc_tran (company_id, cost_center_id, tran_date) WHERE cost_center_id IS NOT NULL;
CREATE INDEX ix_wacc_vehicle_date
    ON wacc_tran (company_id, vehicle_id, tran_date) WHERE vehicle_id IS NOT NULL;
CREATE INDEX ix_wacc_voucher ON wacc_tran (voucher_id);

-- Ledgers, parties, items
CREATE INDEX ix_ledger_company_group ON acc_ledger (company_id, group_id);
CREATE INDEX ix_customer_active      ON tbl_customer_master (company_id, is_active);
CREATE INDEX ix_vendor_active        ON tbl_vendor_master (company_id, is_active);
CREATE INDEX ix_item_company_active  ON tbl_item_master (company_id, is_active);
CREATE INDEX ix_item_company_hsn     ON tbl_item_master (company_id, hsn_sac_code);
CREATE INDEX ix_stock_item_date      ON tbl_stock_tran (company_id, item_id, tran_date);

-- Fleet
CREATE INDEX ix_trip_vehicle_date    ON tbl_vehicle_trip (company_id, vehicle_id, trip_date);
CREATE INDEX ix_expense_vehicle_date ON tbl_vehicle_expense (company_id, vehicle_id, expense_date);
CREATE INDEX ix_vehicle_insurance_exp ON tbl_vehicle_master (company_id, insurance_expiry);
CREATE INDEX ix_vehicle_permit_exp    ON tbl_vehicle_master (company_id, permit_expiry);
CREATE INDEX ix_vehicle_fitness_exp   ON tbl_vehicle_master (company_id, fitness_expiry);
CREATE INDEX ix_vehicle_puc_exp       ON tbl_vehicle_master (company_id, puc_expiry);

-- Loans and bank
CREATE INDEX ix_loan_status_next_emi ON tbl_loanmaster (company_id, loan_status, next_emi_date);
CREATE INDEX ix_emi_loan_date        ON tbl_emipartpayment_master (loan_id, payment_date);
CREATE INDEX ix_recon_bank_date      ON tbl_bank_reconciliation (bank_account_id, statement_date);

-- Security and audit
CREATE INDEX ix_access_user_menu ON tbl_user_accesstype_master (user_id, menu_id);
CREATE INDEX ix_menuperm_user    ON tbl_menupermission (user_id, menu_id);
CREATE INDEX ix_audit_record     ON tbl_audit_log (company_id, table_name, record_id, created_at);
CREATE INDEX ix_audit_created_at ON tbl_audit_log (created_at);


-- =====================================================================
-- END OF table.txt  (next: fn.txt)
-- =====================================================================
