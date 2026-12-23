-- Compliance: AML rules engine + watchlist name screening, with RM case handling.
-- All watchlist entities are FICTIONAL. List names (OFAC, EU, UN, UK) are real programmes,
-- but nobody real is named.

ALTER TABLE bulk_payment_jobs ADD COLUMN compliance_status text NOT NULL DEFAULT 'CLEAR'
    CHECK (compliance_status IN ('CLEAR', 'FLAGGED', 'ESCALATED'));

CREATE TABLE compliance_aml_rules (
    rule_code text PRIMARY KEY,
    rule_name text NOT NULL,
    description text NOT NULL,
    severity text NOT NULL,
    score int NOT NULL,
    regulation text,
    is_active boolean NOT NULL DEFAULT true
);

CREATE TABLE compliance_country_risk (
    country_code text PRIMARY KEY,
    country_name text NOT NULL,
    risk_rating text NOT NULL CHECK (risk_rating IN ('LOW', 'MEDIUM', 'HIGH', 'PROHIBITED')),
    risk_score int NOT NULL DEFAULT 0,
    rationale text
);

CREATE TABLE compliance_watchlist (
    wc_ref text PRIMARY KEY,
    entity_name text NOT NULL,
    entity_type text NOT NULL,
    category text NOT NULL,
    list_source text NOT NULL,
    country text,
    aliases text[] NOT NULL DEFAULT '{}',
    dob_or_reg text,
    listed_date date,
    risk_score int NOT NULL DEFAULT 50,
    summary text,
    is_active boolean NOT NULL DEFAULT true
);

CREATE TABLE compliance_decision_codes (
    code text PRIMARY KEY,
    label text NOT NULL,
    outcome text NOT NULL CHECK (outcome IN ('APPROVE', 'REJECT')),
    guidance text,
    sort_order int NOT NULL DEFAULT 100
);

-- One row per payment row screened.
CREATE TABLE compliance_screenings (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    job_id uuid NOT NULL REFERENCES bulk_payment_jobs(id) ON DELETE CASCADE,
    row_index int NOT NULL,
    screened_name text NOT NULL,
    screened_country text,
    amount numeric(18, 2) NOT NULL,
    currency text NOT NULL,
    wc_status text NOT NULL CHECK (wc_status IN ('NO_MATCH', 'POTENTIAL_MATCH', 'CONFIRMED_MATCH')),
    wc_top_score numeric(5, 2) NOT NULL DEFAULT 0,
    wc_matches jsonb NOT NULL DEFAULT '[]'::jsonb,
    aml_score int NOT NULL DEFAULT 0,
    aml_band text NOT NULL CHECK (aml_band IN ('LOW', 'MEDIUM', 'HIGH')),
    aml_status text NOT NULL CHECK (aml_status IN ('CLEAR', 'REVIEW')),
    triggered jsonb NOT NULL DEFAULT '[]'::jsonb,
    screened_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (job_id, row_index)
);

-- One case per flagged payment (job). The RM decides it, or escalates it.
CREATE TABLE compliance_cases (
    job_id uuid PRIMARY KEY REFERENCES bulk_payment_jobs(id) ON DELETE CASCADE,
    status text NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN', 'ESCALATED', 'APPROVED', 'REJECTED')),
    flagged_rows int NOT NULL,
    top_score int NOT NULL,
    wc_hits int NOT NULL DEFAULT 0,
    opened_at timestamptz NOT NULL DEFAULT now(),
    escalated_by uuid REFERENCES users(id),
    escalated_at timestamptz,
    escalation_note text,
    decided_by uuid REFERENCES users(id),
    decided_at timestamptz,
    decision_code text REFERENCES compliance_decision_codes(code),
    decision_reason text
);
CREATE INDEX idx_compliance_cases_status ON compliance_cases(status);

INSERT INTO system_config (key, value, description) VALUES
    ('aml_reporting_threshold', '44000', 'AML: single-payment reporting threshold in home currency (about MUR 2,000,000)'),
    ('aml_name_confirmed_score', '92', 'Watchlist name match score treated as a confirmed match'),
    ('aml_name_potential_score', '78', 'Watchlist name match score treated as a potential match')
ON CONFLICT (key) DO NOTHING;

INSERT INTO compliance_aml_rules (rule_code, rule_name, description, severity, score, regulation) VALUES
 ('AML-001','High-value payment','Single payment exceeds the reporting threshold (about MUR 2,000,000).','MEDIUM',25,'FIAMLA 2002 s.14 - large transaction reporting'),
 ('AML-002','Potential structuring','Amount sits within 5% below the reporting threshold, which can indicate structuring.','HIGH',40,'FIAMLA 2002 s.14 / FIU guidance'),
 ('AML-003','High-risk jurisdiction','Beneficiary country carries a HIGH or PROHIBITED internal risk rating.','HIGH',35,'AML/CFT Handbook - country risk'),
 ('AML-004','New beneficiary','First payment from this customer to this beneficiary; no established relationship.','LOW',10,'CDD - ongoing monitoring'),
 ('AML-005','Beneficiary velocity','Three or more payments to the same beneficiary in the last seven days.','MEDIUM',25,'Transaction monitoring - velocity'),
 ('AML-009','Round-amount payment','Large payment for an exactly round amount, atypical of commercial invoicing.','LOW',10,'Transaction monitoring - anomaly'),
 ('AML-010','Customer profile deviation','Amount is more than three times the customer''s average settled payment.','MEDIUM',25,'CDD - expected account activity'),
 ('AML-012','Unspecified purpose','Payment declared with the generic purpose OTHER.','LOW',10,'Purpose-of-payment risk weighting');

INSERT INTO compliance_country_risk (country_code, country_name, risk_rating, risk_score, rationale) VALUES
 ('MU','Mauritius','LOW',0,'Domestic jurisdiction'),
 ('GB','United Kingdom','LOW',0,'FATF member, strong AML/CFT framework'),
 ('FR','France','LOW',0,'FATF member, EU AML directives'),
 ('DE','Germany','LOW',0,'FATF member, EU AML directives'),
 ('US','United States','LOW',0,'FATF member'),
 ('SG','Singapore','LOW',0,'FATF member, strong supervision'),
 ('IN','India','MEDIUM',10,'High trade volume corridor; enhanced checks'),
 ('CN','China','MEDIUM',15,'Trade-based laundering typologies; verify goods and end user'),
 ('AE','United Arab Emirates','MEDIUM',20,'Re-export hub; verify end user'),
 ('ZA','South Africa','MEDIUM',15,'Regional corridor under enhanced monitoring'),
 ('TR','Turkey','HIGH',30,'Enhanced due diligence required by policy'),
 ('PA','Panama','HIGH',30,'Offshore secrecy risk; verify beneficial ownership'),
 ('SC','Seychelles','HIGH',25,'Offshore structures; verify beneficial ownership'),
 ('CY','Cyprus','HIGH',25,'Shell company exposure; verify substance'),
 ('LB','Lebanon','HIGH',35,'Elevated jurisdiction risk'),
 ('MM','Myanmar','PROHIBITED',60,'Prohibited under bank policy'),
 ('IR','Iran','PROHIBITED',100,'Comprehensive sanctions'),
 ('KP','North Korea','PROHIBITED',100,'Comprehensive sanctions'),
 ('SY','Syria','PROHIBITED',100,'Comprehensive sanctions');

INSERT INTO compliance_decision_codes (code, label, outcome, guidance, sort_order) VALUES
 ('DR-A01','False positive: identity details do not match','APPROVE','Say which details differ (date of birth, country, registration number).',10),
 ('DR-A02','Documentary evidence satisfactory','APPROVE','Reference the invoice or contract reviewed.',20),
 ('DR-A03','Established relationship verified','APPROVE','Reference earlier settled payments to the same beneficiary.',30),
 ('DR-A04','Customer explanation obtained and accepted','APPROVE','Record who confirmed, when and how.',40),
 ('DR-A05','Within approved customer risk appetite','APPROVE','Reference the approval held on file.',50),
 ('DR-R01','Confirmed watchlist match','REJECT','Payment must not proceed.',60),
 ('DR-R02','Prohibited or restricted jurisdiction','REJECT','Bank policy does not allow this corridor.',70),
 ('DR-R03','Supporting documents insufficient','REJECT','State what is missing.',80),
 ('DR-R04','Customer unable to explain the payment','REJECT','Record the contact attempts made.',90),
 ('DR-R05','Inconsistent with customer profile','REJECT','Reference the expected activity on file.',100);

-- Fictional watchlist.
INSERT INTO compliance_watchlist (wc_ref, entity_name, entity_type, category, list_source, country, aliases, dob_or_reg, listed_date, risk_score, summary) VALUES
 ('WC-2001101','Karim Doustani','INDIVIDUAL','SANCTION','OFAC SDN','IR',ARRAY['K. Doustani','Karim Dostani'],'DOB 1971-04-18','2019-06-11',95,'Designated under a counter-proliferation programme. Asset freeze and transaction prohibition apply.'),
 ('WC-2001102','Orlanov Petrochem Holdings LLC','ENTITY','SANCTION','EU Consolidated','RU',ARRAY['Orlanov Petrochem','OPH LLC'],'Reg. 7745102938','2022-03-15',90,'Sectoral restrictions on financing and technology transfer.'),
 ('WC-2001103','Sunharbour Marine Services Ltd','ENTITY','SANCTION','UK HMT/OFSI','MM',ARRAY['Sunharbour Marine','SMS Ltd'],'Reg. C-88214','2021-11-02',88,'Listed for facilitating sanctioned petroleum shipments via ship-to-ship transfers.'),
 ('WC-2001104','Teodoro Malvarez','INDIVIDUAL','SANCTION','OFAC SDN','PA',ARRAY['T. Malvarez','Teo Malvarez'],'DOB 1966-09-30','2018-02-20',92,'Designated under a narcotics trafficking programme.'),
 ('WC-2001105','Nadezhda Kolvarenko','INDIVIDUAL','SANCTION','UN Consolidated','SY',ARRAY['N. Kolvarenko','Nadia Kolvarenko'],'DOB 1980-01-07','2020-08-19',90,'Asset freeze; travel ban.'),
 ('WC-2001106','Halcyon Gate Trading FZE','ENTITY','SANCTION','OFAC SDN','AE',ARRAY['Halcyon Gate','HGT FZE'],'Reg. FZE-55120','2023-05-04',85,'Procurement front company for restricted dual-use goods.'),
 ('WC-2002201','Vincent Harmsworth-Doyle','INDIVIDUAL','PEP','World-Check Premium','GB',ARRAY['V. Harmsworth Doyle','Vince Doyle'],'DOB 1958-12-02','2017-01-10',55,'Former senior government minister; politically exposed person.'),
 ('WC-2002202','Reshma Gokhool-Anand','INDIVIDUAL','PEP','World-Check Premium','MU',ARRAY['R. Gokhool Anand','Reshma Anand'],'DOB 1969-07-23','2020-02-27',50,'Senior public official; politically exposed person.'),
 ('WC-2002203','Sergei Valtonen','INDIVIDUAL','PEP','World-Check Premium','CY',ARRAY['S. Valtonen'],'DOB 1962-03-14','2019-09-30',55,'Head of a state-owned enterprise.'),
 ('WC-2003301','Blue Meridian Commodities Ltd','ENTITY','ADVERSE_MEDIA','World-Check Premium','SC',ARRAY['Blue Meridian','BMC Ltd'],'Reg. 202188','2022-06-12',60,'Press reports allege involvement in trade-based money laundering.'),
 ('WC-2003302','Dmitri Ashkenov','INDIVIDUAL','ADVERSE_MEDIA','World-Check Premium','TR',ARRAY['D. Ashkenov','Dimitri Ashkenov'],'DOB 1975-05-29','2021-04-08',58,'Reported in connection with an investigation into invoice fraud.'),
 ('WC-2003303','Cassandra Whitlock','INDIVIDUAL','LAW_ENFORCEMENT','Interpol','US',ARRAY['C. Whitlock','Cassie Whitlock'],'DOB 1983-10-11','2022-11-21',70,'Subject of an international arrest warrant for fraud.');
