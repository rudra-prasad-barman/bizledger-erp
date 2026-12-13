-- BizLedger shop backend restructure for the bizledger database.
-- Apply after ERP_DATABASE_CREATE.txt on a fresh PostgreSQL 13+ database.
-- Indian district names are based on the government-published list at
-- https://igod.gov.in/sg/district/states (snapshot: 2026-09).

BEGIN;

CREATE TABLE tbl_state_master (
    state_id    INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    state_name  VARCHAR(100) NOT NULL UNIQUE,
    state_code  CHAR(2) NOT NULL UNIQUE,
    is_ut       BOOLEAN NOT NULL DEFAULT FALSE,
    is_active   BOOLEAN NOT NULL DEFAULT TRUE
);

CREATE TABLE tbl_district_master (
    district_id   INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    state_id      INT NOT NULL REFERENCES tbl_state_master(state_id),
    district_name VARCHAR(100) NOT NULL,
    is_active     BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_district_state_name UNIQUE (state_id, district_name)
);

INSERT INTO tbl_state_master (state_name, state_code, is_ut) VALUES
    ('Andaman and Nicobar Islands', '35', TRUE),
    ('Andhra Pradesh', '37', FALSE),
    ('Arunachal Pradesh', '12', FALSE),
    ('Assam', '18', FALSE),
    ('Bihar', '10', FALSE),
    ('Chandigarh', '04', TRUE),
    ('Chhattisgarh', '22', FALSE),
    ('Dadra and Nagar Haveli and Daman and Diu', '26', TRUE),
    ('Delhi', '07', TRUE),
    ('Goa', '30', FALSE),
    ('Gujarat', '24', FALSE),
    ('Haryana', '06', FALSE),
    ('Himachal Pradesh', '02', FALSE),
    ('Jammu and Kashmir', '01', TRUE),
    ('Jharkhand', '20', FALSE),
    ('Karnataka', '29', FALSE),
    ('Kerala', '32', FALSE),
    ('Ladakh', '38', TRUE),
    ('Lakshadweep', '31', TRUE),
    ('Madhya Pradesh', '23', FALSE),
    ('Maharashtra', '27', FALSE),
    ('Manipur', '14', FALSE),
    ('Meghalaya', '17', FALSE),
    ('Mizoram', '15', FALSE),
    ('Nagaland', '13', FALSE),
    ('Odisha', '21', FALSE),
    ('Puducherry', '34', TRUE),
    ('Punjab', '03', FALSE),
    ('Rajasthan', '08', FALSE),
    ('Sikkim', '11', FALSE),
    ('Tamil Nadu', '33', FALSE),
    ('Telangana', '36', FALSE),
    ('Tripura', '16', FALSE),
    ('Uttar Pradesh', '09', FALSE),
    ('Uttarakhand', '05', FALSE),
    ('West Bengal', '19', FALSE);

INSERT INTO tbl_district_master (state_id, district_name)
SELECT s.state_id, d.district_name
  FROM (VALUES
    ('Andaman and Nicobar Islands', 'Nicobars'),
    ('Andaman and Nicobar Islands', 'North And Middle Andaman'),
    ('Andaman and Nicobar Islands', 'South Andamans'),
    ('Andhra Pradesh', 'Alluri Sitharama Raju'),
    ('Andhra Pradesh', 'Anakapalli'),
    ('Andhra Pradesh', 'Ananthapuramu'),
    ('Andhra Pradesh', 'Annamayya'),
    ('Andhra Pradesh', 'Bapatla'),
    ('Andhra Pradesh', 'Chittoor'),
    ('Andhra Pradesh', 'Dr. B.R. Ambedkar Konaseema'),
    ('Andhra Pradesh', 'East Godavari'),
    ('Andhra Pradesh', 'Eluru'),
    ('Andhra Pradesh', 'Guntur'),
    ('Andhra Pradesh', 'Kakinada'),
    ('Andhra Pradesh', 'Krishna'),
    ('Andhra Pradesh', 'Kurnool'),
    ('Andhra Pradesh', 'Markapuram'),
    ('Andhra Pradesh', 'Nandyal'),
    ('Andhra Pradesh', 'Ntr'),
    ('Andhra Pradesh', 'Palnadu'),
    ('Andhra Pradesh', 'Parvathipuram Manyam'),
    ('Andhra Pradesh', 'Polavaram'),
    ('Andhra Pradesh', 'Prakasam'),
    ('Andhra Pradesh', 'Sri Potti Sriramulu Nellore'),
    ('Andhra Pradesh', 'Sri Sathya Sai'),
    ('Andhra Pradesh', 'Srikakulam'),
    ('Andhra Pradesh', 'Tirupati'),
    ('Andhra Pradesh', 'Visakhapatnam'),
    ('Andhra Pradesh', 'Vizianagaram'),
    ('Andhra Pradesh', 'West Godavari'),
    ('Andhra Pradesh', 'Y.S.R. Kadapa'),
    ('Arunachal Pradesh', 'Anjaw'),
    ('Arunachal Pradesh', 'Bichom'),
    ('Arunachal Pradesh', 'Changlang'),
    ('Arunachal Pradesh', 'Dibang Valley'),
    ('Arunachal Pradesh', 'East Kameng'),
    ('Arunachal Pradesh', 'East Siang'),
    ('Arunachal Pradesh', 'Kamle'),
    ('Arunachal Pradesh', 'Keyi Panyor'),
    ('Arunachal Pradesh', 'Kra Daadi'),
    ('Arunachal Pradesh', 'Kurung Kumey'),
    ('Arunachal Pradesh', 'Leparada'),
    ('Arunachal Pradesh', 'Lohit'),
    ('Arunachal Pradesh', 'Longding'),
    ('Arunachal Pradesh', 'Lower Dibang Valley'),
    ('Arunachal Pradesh', 'Lower Siang'),
    ('Arunachal Pradesh', 'Lower Subansiri'),
    ('Arunachal Pradesh', 'Namsai'),
    ('Arunachal Pradesh', 'Pakke Kessang'),
    ('Arunachal Pradesh', 'Papum Pare'),
    ('Arunachal Pradesh', 'Shi Yomi'),
    ('Arunachal Pradesh', 'Siang'),
    ('Arunachal Pradesh', 'Tawang'),
    ('Arunachal Pradesh', 'Tirap'),
    ('Arunachal Pradesh', 'Upper Siang'),
    ('Arunachal Pradesh', 'Upper Subansiri'),
    ('Arunachal Pradesh', 'West Kameng'),
    ('Arunachal Pradesh', 'West Siang'),
    ('Assam', 'Bajali'),
    ('Assam', 'Baksa'),
    ('Assam', 'Barpeta'),
    ('Assam', 'Biswanath'),
    ('Assam', 'Bongaigaon'),
    ('Assam', 'Cachar'),
    ('Assam', 'Charaideo'),
    ('Assam', 'Chirang'),
    ('Assam', 'Darrang'),
    ('Assam', 'Dhemaji'),
    ('Assam', 'Dhubri'),
    ('Assam', 'Dibrugarh'),
    ('Assam', 'Dima Hasao'),
    ('Assam', 'Goalpara'),
    ('Assam', 'Golaghat'),
    ('Assam', 'Hailakandi'),
    ('Assam', 'Hojai'),
    ('Assam', 'Jorhat'),
    ('Assam', 'Kamrup'),
    ('Assam', 'Kamrup Metro'),
    ('Assam', 'Karbi Anglong'),
    ('Assam', 'Kokrajhar'),
    ('Assam', 'Lakhimpur'),
    ('Assam', 'Majuli'),
    ('Assam', 'Marigaon'),
    ('Assam', 'Nagaon'),
    ('Assam', 'Nalbari'),
    ('Assam', 'Sivasagar'),
    ('Assam', 'Sonitpur'),
    ('Assam', 'South Salmara Mancachar'),
    ('Assam', 'Sribhumi'),
    ('Assam', 'Tamulpur'),
    ('Assam', 'Tinsukia'),
    ('Assam', 'Udalguri'),
    ('Assam', 'West Karbi Anglong'),
    ('Chandigarh', 'Chandigarh'),
    ('Dadra and Nagar Haveli and Daman and Diu', 'Dadra And Nagar Haveli'),
    ('Dadra and Nagar Haveli and Daman and Diu', 'Daman'),
    ('Dadra and Nagar Haveli and Daman and Diu', 'Diu'),
    ('Delhi', 'Central'),
    ('Delhi', 'Central North'),
    ('Delhi', 'East'),
    ('Delhi', 'New Delhi'),
    ('Delhi', 'North'),
    ('Delhi', 'North East'),
    ('Delhi', 'North West'),
    ('Delhi', 'Old Delhi'),
    ('Delhi', 'Outer North'),
    ('Delhi', 'South'),
    ('Delhi', 'South East'),
    ('Delhi', 'South West'),
    ('Delhi', 'West'),
    ('Goa', 'Kushavati'),
    ('Goa', 'North Goa'),
    ('Goa', 'South Goa'),
    ('Bihar', 'Araria'),
    ('Bihar', 'Arwal'),
    ('Bihar', 'Aurangabad'),
    ('Bihar', 'Banka'),
    ('Bihar', 'Begusarai'),
    ('Bihar', 'Bhagalpur'),
    ('Bihar', 'Bhojpur'),
    ('Bihar', 'Buxar'),
    ('Bihar', 'Darbhanga'),
    ('Bihar', 'Gaya'),
    ('Bihar', 'Gopalganj'),
    ('Bihar', 'Jamui'),
    ('Bihar', 'Jehanabad'),
    ('Bihar', 'Kaimur (Bhabua)'),
    ('Bihar', 'Katihar'),
    ('Bihar', 'Khagaria'),
    ('Bihar', 'Kishanganj'),
    ('Bihar', 'Lakhisarai'),
    ('Bihar', 'Madhepura'),
    ('Bihar', 'Madhubani'),
    ('Bihar', 'Munger'),
    ('Bihar', 'Muzaffarpur'),
    ('Bihar', 'Nalanda'),
    ('Bihar', 'Nawada'),
    ('Bihar', 'Pashchim Champaran'),
    ('Bihar', 'Patna'),
    ('Bihar', 'Purbi Champaran'),
    ('Bihar', 'Purnia'),
    ('Bihar', 'Rohtas'),
    ('Bihar', 'Saharsa'),
    ('Bihar', 'Samastipur'),
    ('Bihar', 'Saran'),
    ('Bihar', 'Sheikhpura'),
    ('Bihar', 'Sheohar'),
    ('Bihar', 'Sitamarhi'),
    ('Bihar', 'Siwan'),
    ('Bihar', 'Supaul'),
    ('Bihar', 'Vaishali'),
    ('Chhattisgarh', 'Balod'),
    ('Chhattisgarh', 'Balodabazar-Bhatapara'),
    ('Chhattisgarh', 'Balrampur-Ramanujganj'),
    ('Chhattisgarh', 'Bastar'),
    ('Chhattisgarh', 'Bemetara'),
    ('Chhattisgarh', 'Bijapur'),
    ('Chhattisgarh', 'Bilaspur'),
    ('Chhattisgarh', 'Dakshin Bastar Dantewada'),
    ('Chhattisgarh', 'Dhamtari'),
    ('Chhattisgarh', 'Durg'),
    ('Chhattisgarh', 'Gariyaband'),
    ('Chhattisgarh', 'Gaurela-Pendra-Marwahi'),
    ('Chhattisgarh', 'Janjgir-Champa'),
    ('Chhattisgarh', 'Jashpur'),
    ('Chhattisgarh', 'Kabeerdham'),
    ('Chhattisgarh', 'Khairagarh-Chhuikhadan-Gandai'),
    ('Chhattisgarh', 'Kondagaon'),
    ('Chhattisgarh', 'Korba'),
    ('Chhattisgarh', 'Korea'),
    ('Chhattisgarh', 'Mahasamund'),
    ('Chhattisgarh', 'Manendragarh-Chirmiri-Bharatpur(M C B)'),
    ('Chhattisgarh', 'Mohla-Manpur-Ambagarh Chouki'),
    ('Chhattisgarh', 'Mungeli'),
    ('Chhattisgarh', 'Narayanpur'),
    ('Chhattisgarh', 'Raigarh'),
    ('Chhattisgarh', 'Raipur'),
    ('Chhattisgarh', 'Rajnandgaon'),
    ('Chhattisgarh', 'Sakti'),
    ('Chhattisgarh', 'Sarangarh-Bilaigarh'),
    ('Chhattisgarh', 'Sukma'),
    ('Chhattisgarh', 'Surajpur'),
    ('Chhattisgarh', 'Surguja'),
    ('Chhattisgarh', 'Uttar Bastar Kanker'),
    ('Haryana', 'Ambala'),
    ('Haryana', 'Bhiwani'),
    ('Haryana', 'Charkhi Dadri'),
    ('Haryana', 'Faridabad'),
    ('Haryana', 'Fatehabad'),
    ('Haryana', 'Gurugram'),
    ('Haryana', 'Hansi'),
    ('Haryana', 'Hisar'),
    ('Haryana', 'Jhajjar'),
    ('Haryana', 'Jind'),
    ('Haryana', 'Kaithal'),
    ('Haryana', 'Karnal'),
    ('Haryana', 'Kurukshetra'),
    ('Haryana', 'Mahendragarh'),
    ('Haryana', 'Nuh'),
    ('Haryana', 'Palwal'),
    ('Haryana', 'Panchkula'),
    ('Haryana', 'Panipat'),
    ('Haryana', 'Rewari'),
    ('Haryana', 'Rohtak'),
    ('Haryana', 'Sirsa'),
    ('Haryana', 'Sonipat'),
    ('Haryana', 'Yamunanagar'),
    ('Jammu and Kashmir', 'Anantnag'),
    ('Jammu and Kashmir', 'Bandipora'),
    ('Jammu and Kashmir', 'Baramulla'),
    ('Jammu and Kashmir', 'Budgam'),
    ('Jammu and Kashmir', 'Doda'),
    ('Jammu and Kashmir', 'Ganderbal'),
    ('Jammu and Kashmir', 'Jammu'),
    ('Jammu and Kashmir', 'Kathua'),
    ('Jammu and Kashmir', 'Kishtwar'),
    ('Jammu and Kashmir', 'Kulgam'),
    ('Jammu and Kashmir', 'Kupwara'),
    ('Jammu and Kashmir', 'Poonch'),
    ('Jammu and Kashmir', 'Pulwama'),
    ('Jammu and Kashmir', 'Rajouri'),
    ('Jammu and Kashmir', 'Ramban'),
    ('Jammu and Kashmir', 'Reasi'),
    ('Jammu and Kashmir', 'Samba'),
    ('Jammu and Kashmir', 'Shopian'),
    ('Jammu and Kashmir', 'Srinagar'),
    ('Jammu and Kashmir', 'Udhampur'),
    ('Gujarat', 'Ahmedabad'),
    ('Gujarat', 'Amreli'),
    ('Gujarat', 'Anand'),
    ('Gujarat', 'Arvalli'),
    ('Gujarat', 'Banas Kantha'),
    ('Gujarat', 'Bharuch'),
    ('Gujarat', 'Bhavnagar'),
    ('Gujarat', 'Botad'),
    ('Gujarat', 'Chhotaudepur'),
    ('Gujarat', 'Dahod'),
    ('Gujarat', 'Dangs'),
    ('Gujarat', 'Devbhumi Dwarka'),
    ('Gujarat', 'Gandhinagar'),
    ('Gujarat', 'Gir Somnath'),
    ('Gujarat', 'Jamnagar'),
    ('Gujarat', 'Junagadh'),
    ('Gujarat', 'Kachchh'),
    ('Gujarat', 'Kheda'),
    ('Gujarat', 'Mahesana'),
    ('Gujarat', 'Mahisagar'),
    ('Gujarat', 'Morbi'),
    ('Gujarat', 'Narmada'),
    ('Gujarat', 'Navsari'),
    ('Gujarat', 'Panch Mahals'),
    ('Gujarat', 'Patan'),
    ('Gujarat', 'Porbandar'),
    ('Gujarat', 'Rajkot'),
    ('Gujarat', 'Sabar Kantha'),
    ('Gujarat', 'Surat'),
    ('Gujarat', 'Surendranagar'),
    ('Gujarat', 'Tapi'),
    ('Gujarat', 'Vadodara'),
    ('Gujarat', 'Valsad'),
    ('Gujarat', 'Vav-Tharad'),
    ('Jharkhand', 'Bokaro'),
    ('Jharkhand', 'Chatra'),
    ('Jharkhand', 'Deoghar'),
    ('Jharkhand', 'Dhanbad'),
    ('Jharkhand', 'Dumka'),
    ('Jharkhand', 'East Singhbum'),
    ('Jharkhand', 'Garhwa'),
    ('Jharkhand', 'Giridih'),
    ('Jharkhand', 'Godda'),
    ('Jharkhand', 'Gumla'),
    ('Jharkhand', 'Hazaribagh'),
    ('Jharkhand', 'Jamtara'),
    ('Jharkhand', 'Khunti'),
    ('Jharkhand', 'Koderma'),
    ('Jharkhand', 'Latehar'),
    ('Jharkhand', 'Lohardaga'),
    ('Jharkhand', 'Pakur'),
    ('Jharkhand', 'Palamu'),
    ('Jharkhand', 'Ramgarh'),
    ('Jharkhand', 'Ranchi'),
    ('Jharkhand', 'Sahebganj'),
    ('Jharkhand', 'Saraikela Kharsawan'),
    ('Jharkhand', 'Simdega'),
    ('Jharkhand', 'West Singhbhum'),
    ('Kerala', 'Alappuzha'),
    ('Kerala', 'Ernakulam'),
    ('Kerala', 'Idukki'),
    ('Kerala', 'Kannur'),
    ('Kerala', 'Kasaragod'),
    ('Kerala', 'Kollam'),
    ('Kerala', 'Kottayam'),
    ('Kerala', 'Kozhikode'),
    ('Kerala', 'Malappuram'),
    ('Kerala', 'Palakkad'),
    ('Kerala', 'Pathanamthitta'),
    ('Kerala', 'Thiruvananthapuram'),
    ('Kerala', 'Thrissur'),
    ('Kerala', 'Wayanad'),
    ('Ladakh', 'Kargil'),
    ('Ladakh', 'Leh Ladakh'),
    ('Lakshadweep', 'Lakshadweep District'),
    ('Karnataka', 'Bagalkote'),
    ('Karnataka', 'Ballari'),
    ('Karnataka', 'Belagavi'),
    ('Karnataka', 'Bengaluru Rural'),
    ('Karnataka', 'Bengaluru South'),
    ('Karnataka', 'Bengaluru Urban'),
    ('Karnataka', 'Bidar'),
    ('Karnataka', 'Chamarajanagar'),
    ('Karnataka', 'Chikkaballapura'),
    ('Karnataka', 'Chikkamagaluru'),
    ('Karnataka', 'Chitradurga'),
    ('Karnataka', 'Dakshina Kannada'),
    ('Karnataka', 'Davanagere'),
    ('Karnataka', 'Dharwad'),
    ('Karnataka', 'Gadag'),
    ('Karnataka', 'Hassan'),
    ('Karnataka', 'Haveri'),
    ('Karnataka', 'Kalaburagi'),
    ('Karnataka', 'Kodagu'),
    ('Karnataka', 'Kolar'),
    ('Karnataka', 'Koppal'),
    ('Karnataka', 'Mandya'),
    ('Karnataka', 'Mysuru'),
    ('Karnataka', 'Raichur'),
    ('Karnataka', 'Shivamogga'),
    ('Karnataka', 'Tumakuru'),
    ('Karnataka', 'Udupi'),
    ('Karnataka', 'Uttara Kannada'),
    ('Karnataka', 'Vijayanagara'),
    ('Karnataka', 'Vijayapura'),
    ('Karnataka', 'Yadgir'),
    ('Himachal Pradesh', 'Bilaspur'),
    ('Himachal Pradesh', 'Chamba'),
    ('Himachal Pradesh', 'Hamirpur'),
    ('Himachal Pradesh', 'Kangra'),
    ('Himachal Pradesh', 'Kinnaur'),
    ('Himachal Pradesh', 'Kullu'),
    ('Himachal Pradesh', 'Lahaul And Spiti'),
    ('Himachal Pradesh', 'Mandi'),
    ('Himachal Pradesh', 'Shimla'),
    ('Himachal Pradesh', 'Sirmaur'),
    ('Himachal Pradesh', 'Solan'),
    ('Himachal Pradesh', 'Una'),
    ('Manipur', 'Bishnupur'),
    ('Manipur', 'Chandel'),
    ('Manipur', 'Churachandpur'),
    ('Manipur', 'Imphal East'),
    ('Manipur', 'Imphal West'),
    ('Manipur', 'Jiribam'),
    ('Manipur', 'Kakching'),
    ('Manipur', 'Kamjong'),
    ('Manipur', 'Kangpokpi'),
    ('Manipur', 'Noney'),
    ('Manipur', 'Pherzawl'),
    ('Manipur', 'Senapati'),
    ('Manipur', 'Tamenglong'),
    ('Manipur', 'Tengnoupal'),
    ('Manipur', 'Thoubal'),
    ('Manipur', 'Ukhrul'),
    ('Meghalaya', 'East Garo Hills'),
    ('Meghalaya', 'East Jaintia Hills'),
    ('Meghalaya', 'East Khasi Hills'),
    ('Meghalaya', 'Eastern West Khasi Hills'),
    ('Meghalaya', 'North Garo Hills'),
    ('Meghalaya', 'Ri Bhoi'),
    ('Meghalaya', 'South Garo Hills'),
    ('Meghalaya', 'South West Garo Hills'),
    ('Meghalaya', 'South West Khasi Hills'),
    ('Meghalaya', 'West Garo Hills'),
    ('Meghalaya', 'West Jaintia Hills'),
    ('Meghalaya', 'West Khasi Hills'),
    ('Mizoram', 'Aizawl'),
    ('Mizoram', 'Champhai'),
    ('Mizoram', 'Hnahthial'),
    ('Mizoram', 'Khawzawl'),
    ('Mizoram', 'Kolasib'),
    ('Mizoram', 'Lawngtlai'),
    ('Mizoram', 'Lunglei'),
    ('Mizoram', 'Mamit'),
    ('Mizoram', 'Saitual'),
    ('Mizoram', 'Serchhip'),
    ('Mizoram', 'Siaha'),
    ('Maharashtra', 'Ahilyanagar'),
    ('Maharashtra', 'Akola'),
    ('Maharashtra', 'Amravati'),
    ('Maharashtra', 'Beed'),
    ('Maharashtra', 'Bhandara'),
    ('Maharashtra', 'Buldhana'),
    ('Maharashtra', 'Chandrapur'),
    ('Maharashtra', 'Chhatrapati Sambhajinagar'),
    ('Maharashtra', 'Dharashiv'),
    ('Maharashtra', 'Dhule'),
    ('Maharashtra', 'Gadchiroli'),
    ('Maharashtra', 'Gondia'),
    ('Maharashtra', 'Hingoli'),
    ('Maharashtra', 'Jalgaon'),
    ('Maharashtra', 'Jalna'),
    ('Maharashtra', 'Kolhapur'),
    ('Maharashtra', 'Latur'),
    ('Maharashtra', 'Mumbai'),
    ('Maharashtra', 'Mumbai Suburban'),
    ('Maharashtra', 'Nagpur'),
    ('Maharashtra', 'Nanded'),
    ('Maharashtra', 'Nandurbar'),
    ('Maharashtra', 'Nashik'),
    ('Maharashtra', 'Palghar'),
    ('Maharashtra', 'Parbhani'),
    ('Maharashtra', 'Pune'),
    ('Maharashtra', 'Raigad'),
    ('Maharashtra', 'Ratnagiri'),
    ('Maharashtra', 'Sangli'),
    ('Maharashtra', 'Satara'),
    ('Maharashtra', 'Sindhudurg'),
    ('Maharashtra', 'Solapur'),
    ('Maharashtra', 'Thane'),
    ('Maharashtra', 'Wardha'),
    ('Maharashtra', 'Washim'),
    ('Maharashtra', 'Yavatmal'),
    ('Nagaland', 'Chumoukedima'),
    ('Nagaland', 'Dimapur'),
    ('Nagaland', 'Kiphire'),
    ('Nagaland', 'Kohima'),
    ('Nagaland', 'Longleng'),
    ('Nagaland', 'Meluri'),
    ('Nagaland', 'Mokokchung'),
    ('Nagaland', 'Mon'),
    ('Nagaland', 'Niuland'),
    ('Nagaland', 'Noklak'),
    ('Nagaland', 'Peren'),
    ('Nagaland', 'Phek'),
    ('Nagaland', 'Shamator'),
    ('Nagaland', 'Tseminyu'),
    ('Nagaland', 'Tuensang'),
    ('Nagaland', 'Wokha'),
    ('Nagaland', 'Zunheboto'),
    ('Puducherry', 'Karaikal'),
    ('Puducherry', 'Puducherry'),
    ('Punjab', 'Amritsar'),
    ('Punjab', 'Barnala'),
    ('Punjab', 'Bathinda'),
    ('Punjab', 'Faridkot'),
    ('Punjab', 'Fatehgarh Sahib'),
    ('Punjab', 'Fazilka'),
    ('Punjab', 'Ferozepur'),
    ('Punjab', 'Gurdaspur'),
    ('Punjab', 'Hoshiarpur'),
    ('Punjab', 'Jalandhar'),
    ('Punjab', 'Kapurthala'),
    ('Punjab', 'Ludhiana'),
    ('Punjab', 'Malerkotla'),
    ('Punjab', 'Mansa'),
    ('Punjab', 'Moga'),
    ('Punjab', 'Pathankot'),
    ('Punjab', 'Patiala'),
    ('Punjab', 'Rupnagar'),
    ('Punjab', 'S.A.S Nagar'),
    ('Punjab', 'Sangrur'),
    ('Punjab', 'Shahid Bhagat Singh Nagar'),
    ('Punjab', 'Sri Muktsar Sahib'),
    ('Punjab', 'Tarn Taran'),
    ('Madhya Pradesh', 'Agar-Malwa'),
    ('Madhya Pradesh', 'Alirajpur'),
    ('Madhya Pradesh', 'Anuppur'),
    ('Madhya Pradesh', 'Ashoknagar'),
    ('Madhya Pradesh', 'Balaghat'),
    ('Madhya Pradesh', 'Barwani'),
    ('Madhya Pradesh', 'Betul'),
    ('Madhya Pradesh', 'Bhind'),
    ('Madhya Pradesh', 'Bhopal'),
    ('Madhya Pradesh', 'Burhanpur'),
    ('Madhya Pradesh', 'Chhatarpur'),
    ('Madhya Pradesh', 'Chhindwara'),
    ('Madhya Pradesh', 'Damoh'),
    ('Madhya Pradesh', 'Datia'),
    ('Madhya Pradesh', 'Dewas'),
    ('Madhya Pradesh', 'Dhar'),
    ('Madhya Pradesh', 'Dindori'),
    ('Madhya Pradesh', 'Guna'),
    ('Madhya Pradesh', 'Gwalior'),
    ('Madhya Pradesh', 'Harda'),
    ('Madhya Pradesh', 'Indore'),
    ('Madhya Pradesh', 'Jabalpur'),
    ('Madhya Pradesh', 'Jhabua'),
    ('Madhya Pradesh', 'Katni'),
    ('Madhya Pradesh', 'Khandwa (East Nimar)'),
    ('Madhya Pradesh', 'Khargone (West Nimar)'),
    ('Madhya Pradesh', 'MAUGANJ'),
    ('Madhya Pradesh', 'Maihar'),
    ('Madhya Pradesh', 'Mandla'),
    ('Madhya Pradesh', 'Mandsaur'),
    ('Madhya Pradesh', 'Morena'),
    ('Madhya Pradesh', 'Narmadapuram'),
    ('Madhya Pradesh', 'Narsimhapur'),
    ('Madhya Pradesh', 'Neemuch'),
    ('Madhya Pradesh', 'Niwari'),
    ('Madhya Pradesh', 'Pandhurna'),
    ('Madhya Pradesh', 'Panna'),
    ('Madhya Pradesh', 'Raisen'),
    ('Madhya Pradesh', 'Rajgarh'),
    ('Madhya Pradesh', 'Ratlam'),
    ('Madhya Pradesh', 'Rewa'),
    ('Madhya Pradesh', 'Sagar'),
    ('Madhya Pradesh', 'Satna'),
    ('Madhya Pradesh', 'Sehore'),
    ('Madhya Pradesh', 'Seoni'),
    ('Madhya Pradesh', 'Shahdol'),
    ('Madhya Pradesh', 'Shajapur'),
    ('Madhya Pradesh', 'Sheopur'),
    ('Madhya Pradesh', 'Shivpuri'),
    ('Madhya Pradesh', 'Sidhi'),
    ('Madhya Pradesh', 'Singrauli'),
    ('Madhya Pradesh', 'Tikamgarh'),
    ('Madhya Pradesh', 'Ujjain'),
    ('Madhya Pradesh', 'Umaria'),
    ('Madhya Pradesh', 'Vidisha'),
    ('Odisha', 'Anugola'),
    ('Odisha', 'Balangir'),
    ('Odisha', 'Baleshwar'),
    ('Odisha', 'Baragada'),
    ('Odisha', 'Bhadrak'),
    ('Odisha', 'Boudh'),
    ('Odisha', 'Debagada'),
    ('Odisha', 'Dhenkanal'),
    ('Odisha', 'Gajapati'),
    ('Odisha', 'Ganjam'),
    ('Odisha', 'Jagatsinghapur'),
    ('Odisha', 'Jajpur'),
    ('Odisha', 'Jharsuguda'),
    ('Odisha', 'Kalahandi'),
    ('Odisha', 'Kandhamala'),
    ('Odisha', 'Kataka'),
    ('Odisha', 'Kendrapada'),
    ('Odisha', 'Kendujhar'),
    ('Odisha', 'Khordha'),
    ('Odisha', 'Koraput'),
    ('Odisha', 'Malkangiri'),
    ('Odisha', 'Mayurbhanj'),
    ('Odisha', 'Nabarangpur'),
    ('Odisha', 'Nayagada'),
    ('Odisha', 'Nuapada'),
    ('Odisha', 'Puri'),
    ('Odisha', 'Rayagada'),
    ('Odisha', 'Sambalpur'),
    ('Odisha', 'Subarnapur'),
    ('Odisha', 'Sundaragada'),
    ('Sikkim', 'Gangtok'),
    ('Sikkim', 'Gyalshing'),
    ('Sikkim', 'Mangan'),
    ('Sikkim', 'Namchi'),
    ('Sikkim', 'Pakyong'),
    ('Sikkim', 'Soreng'),
    ('Telangana', 'Adilabad'),
    ('Telangana', 'Bhadradri Kothagudem'),
    ('Telangana', 'Hanumakonda'),
    ('Telangana', 'Hyderabad'),
    ('Telangana', 'Jagitial'),
    ('Telangana', 'Jangoan'),
    ('Telangana', 'Jayashankar Bhupalapally'),
    ('Telangana', 'Jogulamba Gadwal'),
    ('Telangana', 'Kamareddy'),
    ('Telangana', 'Karimnagar'),
    ('Telangana', 'Khammam'),
    ('Telangana', 'Kumuram Bheem Asifabad'),
    ('Telangana', 'Mahabubabad'),
    ('Telangana', 'Mahabubnagar'),
    ('Telangana', 'Mancherial'),
    ('Telangana', 'Medak'),
    ('Telangana', 'Medchal Malkajgiri'),
    ('Telangana', 'Mulugu'),
    ('Telangana', 'Nagarkurnool'),
    ('Telangana', 'Nalgonda'),
    ('Telangana', 'Narayanpet'),
    ('Telangana', 'Nirmal'),
    ('Telangana', 'Nizamabad'),
    ('Telangana', 'Peddapalli'),
    ('Telangana', 'Rajanna Sircilla'),
    ('Telangana', 'Ranga Reddy'),
    ('Telangana', 'Sangareddy'),
    ('Telangana', 'Siddipet'),
    ('Telangana', 'Suryapet'),
    ('Telangana', 'Vikarabad'),
    ('Telangana', 'Wanaparthy'),
    ('Telangana', 'Warangal'),
    ('Telangana', 'Yadadri Bhuvanagiri'),
    ('Tripura', 'Dhalai'),
    ('Tripura', 'Gomati'),
    ('Tripura', 'Khowai'),
    ('Tripura', 'North Tripura'),
    ('Tripura', 'Sepahijala'),
    ('Tripura', 'South Tripura'),
    ('Tripura', 'Unakoti'),
    ('Tripura', 'West Tripura'),
    ('Rajasthan', 'Ajmer'),
    ('Rajasthan', 'Alwar'),
    ('Rajasthan', 'Balotra'),
    ('Rajasthan', 'Banswara'),
    ('Rajasthan', 'Baran'),
    ('Rajasthan', 'Barmer'),
    ('Rajasthan', 'Beawar'),
    ('Rajasthan', 'Bharatpur'),
    ('Rajasthan', 'Bhilwara'),
    ('Rajasthan', 'Bikaner'),
    ('Rajasthan', 'Bundi'),
    ('Rajasthan', 'Chittorgarh'),
    ('Rajasthan', 'Churu'),
    ('Rajasthan', 'Dausa'),
    ('Rajasthan', 'Deeg'),
    ('Rajasthan', 'Dholpur'),
    ('Rajasthan', 'Didwana-Kuchaman'),
    ('Rajasthan', 'Dungarpur'),
    ('Rajasthan', 'Ganganagar'),
    ('Rajasthan', 'Hanumangarh'),
    ('Rajasthan', 'Jaipur'),
    ('Rajasthan', 'Jaisalmer'),
    ('Rajasthan', 'Jalore'),
    ('Rajasthan', 'Jhalawar'),
    ('Rajasthan', 'Jhunjhunu'),
    ('Rajasthan', 'Jodhpur'),
    ('Rajasthan', 'Karauli'),
    ('Rajasthan', 'Khairthal-Tijara'),
    ('Rajasthan', 'Kota'),
    ('Rajasthan', 'Kotputli-Behror'),
    ('Rajasthan', 'Nagaur'),
    ('Rajasthan', 'Pali'),
    ('Rajasthan', 'Phalodi'),
    ('Rajasthan', 'Pratapgarh'),
    ('Rajasthan', 'Rajsamand'),
    ('Rajasthan', 'Salumbar'),
    ('Rajasthan', 'Sawai Madhopur'),
    ('Rajasthan', 'Sikar'),
    ('Rajasthan', 'Sirohi'),
    ('Rajasthan', 'Tonk'),
    ('Rajasthan', 'Udaipur'),
    ('Uttarakhand', 'Almora'),
    ('Uttarakhand', 'Bageshwar'),
    ('Uttarakhand', 'Chamoli'),
    ('Uttarakhand', 'Champawat'),
    ('Uttarakhand', 'Dehradun'),
    ('Uttarakhand', 'Haridwar'),
    ('Uttarakhand', 'Nainital'),
    ('Uttarakhand', 'Pauri Garhwal'),
    ('Uttarakhand', 'Pithoragarh'),
    ('Uttarakhand', 'Rudraprayag'),
    ('Uttarakhand', 'Tehri Garhwal'),
    ('Uttarakhand', 'Udham Singh Nagar'),
    ('Uttarakhand', 'Uttarkashi'),
    ('Tamil Nadu', 'Ariyalur'),
    ('Tamil Nadu', 'Chengalpattu'),
    ('Tamil Nadu', 'Chennai'),
    ('Tamil Nadu', 'Coimbatore'),
    ('Tamil Nadu', 'Cuddalore'),
    ('Tamil Nadu', 'Dharmapuri'),
    ('Tamil Nadu', 'Dindigul'),
    ('Tamil Nadu', 'Erode'),
    ('Tamil Nadu', 'Kallakurichi'),
    ('Tamil Nadu', 'Kancheepuram'),
    ('Tamil Nadu', 'Kanniyakumari'),
    ('Tamil Nadu', 'Karur'),
    ('Tamil Nadu', 'Krishnagiri'),
    ('Tamil Nadu', 'Madurai'),
    ('Tamil Nadu', 'Mayiladuthurai'),
    ('Tamil Nadu', 'Nagapattinam'),
    ('Tamil Nadu', 'Namakkal'),
    ('Tamil Nadu', 'Perambalur'),
    ('Tamil Nadu', 'Pudukkottai'),
    ('Tamil Nadu', 'Ramanathapuram'),
    ('Tamil Nadu', 'Ranipet'),
    ('Tamil Nadu', 'Salem'),
    ('Tamil Nadu', 'Sivaganga'),
    ('Tamil Nadu', 'Tenkasi'),
    ('Tamil Nadu', 'Thanjavur'),
    ('Tamil Nadu', 'The Nilgiris'),
    ('Tamil Nadu', 'Theni'),
    ('Tamil Nadu', 'Thiruvallur'),
    ('Tamil Nadu', 'Thiruvarur'),
    ('Tamil Nadu', 'Thoothukkudi'),
    ('Tamil Nadu', 'Tiruchirappalli'),
    ('Tamil Nadu', 'Tirunelveli'),
    ('Tamil Nadu', 'Tirupathur'),
    ('Tamil Nadu', 'Tiruppur'),
    ('Tamil Nadu', 'Tiruvannamalai'),
    ('Tamil Nadu', 'Vellore'),
    ('Tamil Nadu', 'Viluppuram'),
    ('Tamil Nadu', 'Virudhunagar'),
    ('West Bengal', 'Alipurduar'),
    ('West Bengal', 'Bankura'),
    ('West Bengal', 'Birbhum'),
    ('West Bengal', 'Cooch Behar'),
    ('West Bengal', 'Dakshin Dinajpur'),
    ('West Bengal', 'Darjeeling'),
    ('West Bengal', 'Hooghly'),
    ('West Bengal', 'Howrah'),
    ('West Bengal', 'Jalpaiguri'),
    ('West Bengal', 'Jhargram'),
    ('West Bengal', 'Kalimpong'),
    ('West Bengal', 'Kolkata'),
    ('West Bengal', 'Malda'),
    ('West Bengal', 'Murshidabad'),
    ('West Bengal', 'Nadia'),
    ('West Bengal', 'North 24 Parganas'),
    ('West Bengal', 'Paschim Bardhaman'),
    ('West Bengal', 'Paschim Medinipur'),
    ('West Bengal', 'Purba Bardhaman'),
    ('West Bengal', 'Purba Medinipur'),
    ('West Bengal', 'Purulia'),
    ('West Bengal', 'South 24 Parganas'),
    ('West Bengal', 'Uttar Dinajpur'),
    ('Uttar Pradesh', 'Agra'),
    ('Uttar Pradesh', 'Aligarh'),
    ('Uttar Pradesh', 'Ambedkar Nagar'),
    ('Uttar Pradesh', 'Amethi'),
    ('Uttar Pradesh', 'Amroha'),
    ('Uttar Pradesh', 'Auraiya'),
    ('Uttar Pradesh', 'Ayodhya'),
    ('Uttar Pradesh', 'Azamgarh'),
    ('Uttar Pradesh', 'Baghpat'),
    ('Uttar Pradesh', 'Bahraich'),
    ('Uttar Pradesh', 'Ballia'),
    ('Uttar Pradesh', 'Balrampur'),
    ('Uttar Pradesh', 'Banda'),
    ('Uttar Pradesh', 'Bara Banki'),
    ('Uttar Pradesh', 'Bareilly'),
    ('Uttar Pradesh', 'Basti'),
    ('Uttar Pradesh', 'Bhadohi'),
    ('Uttar Pradesh', 'Bijnor'),
    ('Uttar Pradesh', 'Budaun'),
    ('Uttar Pradesh', 'Bulandshahr'),
    ('Uttar Pradesh', 'Chandauli'),
    ('Uttar Pradesh', 'Chitrakoot'),
    ('Uttar Pradesh', 'Deoria'),
    ('Uttar Pradesh', 'Etah'),
    ('Uttar Pradesh', 'Etawah'),
    ('Uttar Pradesh', 'Farrukhabad'),
    ('Uttar Pradesh', 'Fatehpur'),
    ('Uttar Pradesh', 'Firozabad'),
    ('Uttar Pradesh', 'Gautam Buddha Nagar'),
    ('Uttar Pradesh', 'Ghaziabad'),
    ('Uttar Pradesh', 'Ghazipur'),
    ('Uttar Pradesh', 'Gonda'),
    ('Uttar Pradesh', 'Gorakhpur'),
    ('Uttar Pradesh', 'Hamirpur'),
    ('Uttar Pradesh', 'Hapur'),
    ('Uttar Pradesh', 'Hardoi'),
    ('Uttar Pradesh', 'Hathras'),
    ('Uttar Pradesh', 'Jalaun'),
    ('Uttar Pradesh', 'Jaunpur'),
    ('Uttar Pradesh', 'Jhansi'),
    ('Uttar Pradesh', 'Kannauj'),
    ('Uttar Pradesh', 'Kanpur Dehat'),
    ('Uttar Pradesh', 'Kanpur Nagar'),
    ('Uttar Pradesh', 'Kasganj'),
    ('Uttar Pradesh', 'Kaushambi'),
    ('Uttar Pradesh', 'Kheri'),
    ('Uttar Pradesh', 'Kushinagar'),
    ('Uttar Pradesh', 'Lalitpur'),
    ('Uttar Pradesh', 'Lucknow'),
    ('Uttar Pradesh', 'Mahoba'),
    ('Uttar Pradesh', 'Mahrajganj'),
    ('Uttar Pradesh', 'Mainpuri'),
    ('Uttar Pradesh', 'Mathura'),
    ('Uttar Pradesh', 'Mau'),
    ('Uttar Pradesh', 'Meerut'),
    ('Uttar Pradesh', 'Mirzapur'),
    ('Uttar Pradesh', 'Moradabad'),
    ('Uttar Pradesh', 'Muzaffarnagar'),
    ('Uttar Pradesh', 'Pilibhit'),
    ('Uttar Pradesh', 'Pratapgarh'),
    ('Uttar Pradesh', 'Prayagraj'),
    ('Uttar Pradesh', 'Rae Bareli'),
    ('Uttar Pradesh', 'Rampur'),
    ('Uttar Pradesh', 'Saharanpur'),
    ('Uttar Pradesh', 'Sambhal'),
    ('Uttar Pradesh', 'Sant Kabir Nagar'),
    ('Uttar Pradesh', 'Shahjahanpur'),
    ('Uttar Pradesh', 'Shamli'),
    ('Uttar Pradesh', 'Shrawasti'),
    ('Uttar Pradesh', 'Siddharthnagar'),
    ('Uttar Pradesh', 'Sitapur'),
    ('Uttar Pradesh', 'Sonbhadra'),
    ('Uttar Pradesh', 'Sultanpur'),
    ('Uttar Pradesh', 'Unnao'),
    ('Uttar Pradesh', 'Varanasi')
  ) AS d(state_name, district_name)
  JOIN tbl_state_master s ON s.state_name = d.state_name;

CREATE TABLE tbl_unit_master (
    unit_id        INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id     INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    unit_name      VARCHAR(50) NOT NULL,
    unit_symbol    VARCHAR(20) NOT NULL,
    uqc_code       VARCHAR(15),
    decimal_places SMALLINT NOT NULL DEFAULT 2 CHECK (decimal_places BETWEEN 0 AND 3),
    is_active      BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_unit_company_symbol UNIQUE (company_id, unit_symbol),
    CONSTRAINT uq_unit_company_id UNIQUE (company_id, unit_id)
);

ALTER TABLE acc_financial_year
    ADD COLUMN is_current BOOLEAN NOT NULL DEFAULT FALSE;

WITH selected_year AS (
    SELECT DISTINCT ON (company_id) fy_id
      FROM acc_financial_year
     WHERE NOT is_closed
     ORDER BY company_id, start_date DESC, fy_id DESC
)
UPDATE acc_financial_year fy
   SET is_current = (fy.fy_id = selected_year.fy_id)
  FROM selected_year
 WHERE fy.fy_id = selected_year.fy_id;

CREATE UNIQUE INDEX uq_fy_current
    ON acc_financial_year (company_id) WHERE is_current;

CREATE OR REPLACE FUNCTION fn_get_fy_id(p_company INT, p_date DATE) RETURNS INT
LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_fy INT;
    v_current BOOLEAN;
    v_closed BOOLEAN;
BEGIN
    SELECT fy_id, is_current, is_closed INTO v_fy, v_current, v_closed
      FROM acc_financial_year
     WHERE company_id = p_company AND p_date BETWEEN start_date AND end_date;
    IF v_fy IS NULL THEN
        RAISE EXCEPTION 'No financial year defined for date % (company %)', p_date, p_company;
    END IF;
    IF NOT v_current THEN
        RAISE EXCEPTION 'Financial year for date % is not the active year', p_date;
    END IF;
    IF v_closed THEN
        RAISE EXCEPTION 'Financial year is closed for date %', p_date;
    END IF;
    RETURN v_fy;
END $$;

ALTER TABLE tbl_company_details
    ADD COLUMN state_id INT REFERENCES tbl_state_master(state_id),
    ADD COLUMN district_id INT REFERENCES tbl_district_master(district_id);
ALTER TABLE tbl_vendor_details
    ADD COLUMN state_id INT REFERENCES tbl_state_master(state_id),
    ADD COLUMN district_id INT REFERENCES tbl_district_master(district_id);
ALTER TABLE tbl_customer_details
    ADD COLUMN state_id INT REFERENCES tbl_state_master(state_id),
    ADD COLUMN district_id INT REFERENCES tbl_district_master(district_id);
ALTER TABLE tbl_branch_master
    ADD COLUMN state_id INT REFERENCES tbl_state_master(state_id),
    ADD COLUMN district_id INT REFERENCES tbl_district_master(district_id);

UPDATE tbl_company_details d
   SET state_id = s.state_id
  FROM tbl_state_master s
 WHERE d.state_id IS NULL
   AND (d.state_code = s.state_code OR lower(d.state_name) = lower(s.state_name));
UPDATE tbl_vendor_details d
   SET state_id = s.state_id
  FROM tbl_state_master s
 WHERE d.state_id IS NULL
   AND (d.state_code = s.state_code OR lower(d.state_name) = lower(s.state_name));
UPDATE tbl_customer_details d
   SET state_id = s.state_id
  FROM tbl_state_master s
 WHERE d.state_id IS NULL
   AND (d.state_code = s.state_code OR lower(d.state_name) = lower(s.state_name));

CREATE FUNCTION fn_sync_state_labels() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_name TEXT;
    v_code CHAR(2);
BEGIN
    IF NEW.state_id IS NOT NULL THEN
        SELECT state_name, state_code INTO v_name, v_code
          FROM tbl_state_master WHERE state_id = NEW.state_id AND is_active;
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Choose an active state';
        END IF;
        NEW.state_name := v_name;
        NEW.state_code := v_code;
    END IF;
    IF NEW.district_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_district_master
         WHERE district_id = NEW.district_id AND state_id = NEW.state_id AND is_active
    ) THEN
        RAISE EXCEPTION 'District must belong to the selected state';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_company_details_state_labels
    BEFORE INSERT OR UPDATE OF state_id, district_id ON tbl_company_details
    FOR EACH ROW EXECUTE FUNCTION fn_sync_state_labels();
CREATE TRIGGER trg_vendor_details_state_labels
    BEFORE INSERT OR UPDATE OF state_id, district_id ON tbl_vendor_details
    FOR EACH ROW EXECUTE FUNCTION fn_sync_state_labels();
CREATE TRIGGER trg_customer_details_state_labels
    BEFORE INSERT OR UPDATE OF state_id, district_id ON tbl_customer_details
    FOR EACH ROW EXECUTE FUNCTION fn_sync_state_labels();

CREATE FUNCTION fn_validate_branch_state() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.district_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM tbl_district_master
         WHERE district_id = NEW.district_id AND state_id = NEW.state_id AND is_active
    ) THEN
        RAISE EXCEPTION 'District must belong to the selected state';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_branch_state
    BEFORE INSERT OR UPDATE OF state_id, district_id ON tbl_branch_master
    FOR EACH ROW EXECUTE FUNCTION fn_validate_branch_state();

ALTER TABLE tbl_item_master
    ADD COLUMN primary_unit_id INT,
    ADD COLUMN secondary_unit_id INT,
    ADD COLUMN purchase_rate_unit_id INT,
    ADD COLUMN sale_rate_unit_id INT;

INSERT INTO tbl_unit_master (company_id, unit_name, unit_symbol)
SELECT DISTINCT i.company_id, btrim(u.unit_symbol), btrim(u.unit_symbol)
  FROM tbl_item_master i
 CROSS JOIN LATERAL (VALUES (i.primary_unit), (i.secondary_unit)) AS u(unit_symbol)
 WHERE NULLIF(btrim(u.unit_symbol), '') IS NOT NULL
ON CONFLICT (company_id, unit_symbol) DO NOTHING;

UPDATE tbl_item_master i
   SET primary_unit_id = u.unit_id
  FROM tbl_unit_master u
 WHERE u.company_id = i.company_id
   AND upper(u.unit_symbol) = upper(i.primary_unit);
UPDATE tbl_item_master i
   SET secondary_unit_id = u.unit_id
  FROM tbl_unit_master u
 WHERE u.company_id = i.company_id
   AND upper(u.unit_symbol) = upper(i.secondary_unit);
UPDATE tbl_item_master
   SET purchase_rate_unit_id = primary_unit_id
 WHERE purchase_rate_unit_id IS NULL;
UPDATE tbl_item_master
   SET sale_rate_unit_id = primary_unit_id
 WHERE sale_rate_unit_id IS NULL;

ALTER TABLE tbl_item_master
    ADD CONSTRAINT fk_item_primary_unit_company
        FOREIGN KEY (company_id, primary_unit_id)
        REFERENCES tbl_unit_master(company_id, unit_id),
    ADD CONSTRAINT fk_item_secondary_unit_company
        FOREIGN KEY (company_id, secondary_unit_id)
        REFERENCES tbl_unit_master(company_id, unit_id),
    ADD CONSTRAINT fk_item_purchase_rate_unit_company
        FOREIGN KEY (company_id, purchase_rate_unit_id)
        REFERENCES tbl_unit_master(company_id, unit_id),
    ADD CONSTRAINT fk_item_sale_rate_unit_company
        FOREIGN KEY (company_id, sale_rate_unit_id)
        REFERENCES tbl_unit_master(company_id, unit_id);

CREATE FUNCTION fn_sync_item_unit_symbols() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.primary_unit_id IS NOT NULL THEN
        SELECT unit_symbol INTO NEW.primary_unit
          FROM tbl_unit_master
         WHERE company_id = NEW.company_id AND unit_id = NEW.primary_unit_id AND is_active;
        IF NEW.primary_unit IS NULL THEN
            RAISE EXCEPTION 'Choose an active primary unit for this company';
        END IF;
    ELSIF NULLIF(btrim(NEW.primary_unit), '') IS NOT NULL THEN
        SELECT unit_id INTO NEW.primary_unit_id
          FROM tbl_unit_master
         WHERE company_id = NEW.company_id AND upper(unit_symbol) = upper(btrim(NEW.primary_unit))
           AND is_active;
    END IF;
    IF NEW.secondary_unit_id IS NOT NULL THEN
        SELECT unit_symbol INTO NEW.secondary_unit
          FROM tbl_unit_master
         WHERE company_id = NEW.company_id AND unit_id = NEW.secondary_unit_id AND is_active;
    ELSIF NULLIF(btrim(NEW.secondary_unit), '') IS NOT NULL THEN
        SELECT unit_id INTO NEW.secondary_unit_id
          FROM tbl_unit_master
         WHERE company_id = NEW.company_id AND upper(unit_symbol) = upper(btrim(NEW.secondary_unit))
           AND is_active;
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_item_unit_symbols
    BEFORE INSERT OR UPDATE OF primary_unit_id, secondary_unit_id, primary_unit, secondary_unit
    ON tbl_item_master
    FOR EACH ROW EXECUTE FUNCTION fn_sync_item_unit_symbols();

ALTER TABLE tbl_voucher_master
    ADD COLUMN IF NOT EXISTS paid_amount NUMERIC(14,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS balance_due NUMERIC(14,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS payment_status VARCHAR(10) NOT NULL DEFAULT 'UNPAID',
    ADD COLUMN IF NOT EXISTS original_voucher_id BIGINT REFERENCES tbl_voucher_master(voucher_id),
    ADD COLUMN IF NOT EXISTS is_interstate BOOLEAN NOT NULL DEFAULT FALSE,
    ADD COLUMN IF NOT EXISTS bill_pdf_path TEXT;

ALTER TABLE tbl_voucher_master
    DROP CONSTRAINT IF EXISTS tbl_voucher_master_voucher_type_check,
    DROP CONSTRAINT IF EXISTS tbl_voucher_master_voucher_sub_type_check;
ALTER TABLE tbl_voucher_master
    ADD CONSTRAINT ck_voucher_type CHECK (voucher_type IN
        ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN','RECEIPT','PAYMENT','CONTRA',
         'JOURNAL','VEHICLE_TRIP','LOAN_EMI')),
    ADD CONSTRAINT ck_voucher_sub_type CHECK (voucher_sub_type IS NULL OR voucher_sub_type IN
        ('TAX_INVOICE','BILL_OF_SUPPLY','DEBIT_NOTE','CREDIT_NOTE','OPENING')),
    ADD CONSTRAINT ck_voucher_payment_status CHECK (payment_status IN ('PAID','PARTIAL','UNPAID'));

UPDATE tbl_voucher_master
   SET paid_amount = CASE
            WHEN paid_amount = transaction_amount
             AND balance_due = transaction_amount
            THEN 0 ELSE paid_amount END,
       balance_due = CASE
            WHEN paid_amount = transaction_amount
             AND balance_due = transaction_amount
            THEN transaction_amount
            ELSE GREATEST(transaction_amount-paid_amount,0) END,
       payment_status = CASE
            WHEN paid_amount = transaction_amount
             AND balance_due = transaction_amount
            THEN 'UNPAID'
            WHEN transaction_amount = 0 THEN 'PAID'
            WHEN paid_amount >= transaction_amount THEN 'PAID'
            ELSE 'UNPAID' END;
ALTER TABLE tbl_voucher_master
    DROP CONSTRAINT IF EXISTS ck_voucher_payment_amounts;
ALTER TABLE tbl_voucher_master
    ADD CONSTRAINT ck_voucher_payment_amounts CHECK (
        paid_amount >= 0 AND balance_due >= 0 AND paid_amount + balance_due = transaction_amount);

CREATE OR REPLACE FUNCTION fn_post_finish(
    p_voucher BIGINT, p_taxable NUMERIC, p_cgst NUMERIC, p_sgst NUMERIC,
    p_igst NUMERIC, p_round_off NUMERIC, p_total NUMERIC, p_eway BOOLEAN)
RETURNS VOID LANGUAGE plpgsql AS $$
BEGIN
    PERFORM fn_check_voucher_balance(p_voucher);
    UPDATE tbl_voucher_master
       SET taxable_amount=p_taxable,
           cgst_amount=p_cgst,
           sgst_amount=p_sgst,
           igst_amount=p_igst,
           round_off_amount=p_round_off,
           transaction_amount=p_total,
           paid_amount=CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN 0
               ELSE p_total
           END,
           balance_due=CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN') THEN p_total
               ELSE 0
           END,
           payment_status=CASE
               WHEN voucher_type IN ('SALE','PURCHASE','SALE_RETURN','PURCHASE_RETURN')
                   THEN CASE WHEN p_total=0 THEN 'PAID' ELSE 'UNPAID' END
               ELSE 'PAID'
           END,
           amount_in_words=fn_get_amount_words(p_total),
           eway_bill_required=p_eway,
           voucher_status='POSTED'
     WHERE voucher_id=p_voucher;
END $$;

CREATE FUNCTION fn_set_voucher_place_of_supply() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_company_state CHAR(2);
    v_party_state CHAR(2);
BEGIN
    SELECT state_code INTO v_company_state
      FROM tbl_company_details WHERE company_id = NEW.company_id;
    IF NEW.voucher_type IN ('SALE','SALE_RETURN') AND NEW.customer_id IS NOT NULL THEN
        SELECT s.state_code INTO v_party_state
          FROM tbl_customer_details d
          JOIN tbl_state_master s ON s.state_id = d.state_id
         WHERE d.company_id = NEW.company_id AND d.customer_id = NEW.customer_id;
    ELSIF NEW.voucher_type IN ('PURCHASE','PURCHASE_RETURN') AND NEW.vendor_id IS NOT NULL THEN
        SELECT s.state_code INTO v_party_state
          FROM tbl_vendor_details d
          JOIN tbl_state_master s ON s.state_id = d.state_id
         WHERE d.company_id = NEW.company_id AND d.vendor_id = NEW.vendor_id;
    END IF;
    IF v_company_state IS NOT NULL AND v_party_state IS NOT NULL THEN
        NEW.is_interstate := v_company_state <> v_party_state;
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_voucher_interstate
    BEFORE INSERT OR UPDATE OF customer_id, vendor_id, voucher_type, company_id
    ON tbl_voucher_master
    FOR EACH ROW EXECUTE FUNCTION fn_set_voucher_place_of_supply();

ALTER TABLE tbl_bill_dispatch_eway
    ADD COLUMN IF NOT EXISTS ship_to_name VARCHAR(200),
    ADD COLUMN IF NOT EXISTS ship_to_gstin VARCHAR(15),
    ADD COLUMN IF NOT EXISTS ship_to_pan VARCHAR(10),
    ADD COLUMN IF NOT EXISTS ship_to_state VARCHAR(60);

CREATE TABLE IF NOT EXISTS tbl_voucher_payment_split (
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

CREATE TABLE IF NOT EXISTS tbl_voucher_settlement (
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

CREATE INDEX IF NOT EXISTS ix_voucher_settlement_bill
    ON tbl_voucher_settlement (company_id, bill_voucher_id, settlement_date);

CREATE FUNCTION fn_validate_payment_split() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_mode_type VARCHAR(10);
BEGIN
    SELECT mode_type INTO v_mode_type
      FROM tbl_payment_mode
     WHERE company_id = NEW.company_id AND mode_id = NEW.payment_mode_id AND is_active;
    IF v_mode_type IS NULL THEN
        RAISE EXCEPTION 'Choose an active payment mode for this company';
    END IF;
    IF v_mode_type IN ('BANK','UPI','CHEQUE') AND NEW.bank_account_id IS NULL THEN
        RAISE EXCEPTION 'A bank account is required for this payment mode';
    END IF;
    IF v_mode_type IN ('CASH','CREDIT') AND NEW.bank_account_id IS NOT NULL THEN
        RAISE EXCEPTION 'Cash and Credit / Udhar do not use a bank account';
    END IF;
    IF NEW.bank_account_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM acc_company_bank
         WHERE company_id = NEW.company_id AND account_id = NEW.bank_account_id AND is_active
    ) THEN
        RAISE EXCEPTION 'Choose an active bank account for this company';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_validate_payment_split
    BEFORE INSERT OR UPDATE ON tbl_voucher_payment_split
    FOR EACH ROW EXECUTE FUNCTION fn_validate_payment_split();

ALTER TABLE tbl_code_sequence
    DROP CONSTRAINT IF EXISTS ck_code_sequence_entity;
ALTER TABLE tbl_code_sequence
    ADD CONSTRAINT ck_code_sequence_entity CHECK (
        entity_code = '' OR entity_code IN ('PTR','DST','VND','CUST','EMP','STK'));

UPDATE tbl_payment_mode m
   SET mode_name = CASE m.mode_type
       WHEN 'CASH' THEN 'Cash'
       WHEN 'BANK' THEN 'Bank Transfer (NEFT/IMPS)'
       WHEN 'UPI' THEN 'UPI / QR'
       WHEN 'CHEQUE' THEN 'Cheque'
       WHEN 'CREDIT' THEN 'Credit / Udhar'
       END
 WHERE m.mode_type IN ('CASH','BANK','UPI','CHEQUE','CREDIT');

INSERT INTO tbl_payment_mode (
    company_id, mode_name, mode_type, linked_ledger_id, is_active, display_order
)
SELECT c.company_id, modes.mode_name, modes.mode_type,
       CASE
           WHEN modes.mode_type = 'CASH' THEN fn_get_system_ledger(c.company_id, 'SYS_CASH')
           WHEN modes.mode_type = 'BANK' THEN COALESCE(bank.linked_ledger_id,
               fn_get_system_ledger(c.company_id, 'SYS_CASH'))
           WHEN modes.mode_type IN ('UPI','CHEQUE') THEN COALESCE(bank.linked_ledger_id,
               fn_get_system_ledger(c.company_id, 'SYS_CASH'))
           ELSE fn_get_system_ledger(c.company_id, 'SYS_CASH')
       END,
       TRUE, modes.display_order
  FROM tbl_company_profile c
 CROSS JOIN (VALUES
    ('Cash', 'CASH', 10),
    ('Bank Transfer (NEFT/IMPS)', 'BANK', 20),
    ('UPI / QR', 'UPI', 30),
    ('Cheque', 'CHEQUE', 40),
    ('Credit / Udhar', 'CREDIT', 50)
 ) AS modes(mode_name, mode_type, display_order)
  LEFT JOIN LATERAL (
      SELECT b.linked_ledger_id
        FROM acc_company_bank b
       WHERE b.company_id = c.company_id AND b.is_active
       ORDER BY b.is_default DESC, b.account_id
       LIMIT 1
  ) bank ON TRUE
 WHERE c.is_active
   AND NOT EXISTS (
       SELECT 1 FROM tbl_payment_mode existing
        WHERE existing.company_id = c.company_id AND existing.mode_type = modes.mode_type
   );

UPDATE tbl_manu SET islock = TRUE, menu_api_endpoint = NULL
 WHERE manu_code IS NULL;
UPDATE tbl_manu
   SET menu_name = CASE manu_code
       WHEN 10 THEN 'Admin'
       WHEN 20 THEN 'Item Master'
       WHEN 30 THEN 'Partner'
       WHEN 35 THEN 'Customers'
       WHEN 40 THEN 'Distributor'
       WHEN 50 THEN 'Vendor'
       WHEN 60 THEN 'Stocks'
       WHEN 70 THEN 'Purchase'
       WHEN 80 THEN 'Sale'
       WHEN 90 THEN 'Money & Accounts'
       WHEN 100 THEN 'Car Management'
       WHEN 110 THEN 'GST & Reports'
       WHEN 120 THEN 'HRM'
       END,
       islock = manu_code IN (30,40,100,120)
 WHERE manu_code IN (10,20,30,40,50,60,70,80,90,100,110,120);

INSERT INTO tbl_manu (menu_name, menu_api_endpoint, menu_icon, manu_code, display_order, islock)
VALUES ('Dashboard', '/Home/Index', 'bi-speedometer2', 5, 5, FALSE)
ON CONFLICT (manu_code) DO UPDATE SET
    menu_name = EXCLUDED.menu_name,
    menu_api_endpoint = EXCLUDED.menu_api_endpoint,
    islock = FALSE;

UPDATE tbl_manu SET menu_api_endpoint = CASE manu_code
    WHEN 10 THEN NULL WHEN 20 THEN NULL WHEN 35 THEN NULL WHEN 50 THEN NULL
    WHEN 60 THEN NULL WHEN 70 THEN NULL WHEN 80 THEN NULL WHEN 90 THEN NULL
    WHEN 110 THEN NULL END
 WHERE manu_code IN (10,20,35,50,60,70,80,90,110);

WITH desired(parent_code, name, endpoint, display_order) AS (
    VALUES
      (10, 'Company Info', '/Master/Company/Setup', 1),
      (10, 'Financial Year Master', '/Admin/FinancialYear/Index', 2),
      (10, 'Branch Master', '/Admin/Branch/Index', 3),
      (10, 'Bank Account', '/Master/Masters/Index?section=bank', 4),
      (10, 'Voucher Numbering', '/Admin/CodeSequence/Index', 5),
      (10, 'User Master', '/Master/Users/Index', 6),
      (10, 'UserType Master', '/Admin/UserType/Index', 7),
      (10, 'Menu Permission', '/Master/Users/MenuPermissions', 8),
      (10, 'Branding', '/Master/Branding/Index', 9),
      (10, 'Account Groups', '/Admin/AccountsGroup/Index', 10),
      (10, 'Ledgers', '/Master/Masters/Index?section=ledger', 11),
      (35, 'Add / Manage Customers', '/Customer/Party/Index', 1),
      (35, 'Customer Udhar - Money to Receive', '/Customer/Udhar/Index', 2),
      (50, 'Add / Manage Vendors', '/Vendor/Party/Index', 1),
      (50, 'Vendor Udhar - Money to Pay', '/Vendor/Udhar/Index', 2),
      (20, 'Unit Master', '/Item/Unit/Index', 1),
      (20, 'Category', '/Item/Category/Index', 2),
      (20, 'SubCategory', '/Item/SubCategory/Index', 3),
      (20, 'Product Master', '/Item/Product/Index', 4),
      (20, 'Raw Materials', '/Item/RawMaterial/Index', 5),
      (20, 'Bill of Materials', '/Item/ProductRawMaterial/Index', 6),
      (60, 'Stock Adjustment / Opening', '/Stocks/Stock/Entry', 1),
      (60, 'Stock Register', '/Stocks/Stock/Index', 2),
      (70, 'New Purchase Bill', '/Billing/Bill/Create?billType=PURCHASE', 1),
      (70, 'Purchase Register', '/Billing/Bill/Index?billType=PURCHASE', 2),
      (70, 'Purchase Return - Debit Note', '/Billing/Bill/Create?billType=PURCHASE_RETURN', 3),
      (80, 'New Sale Bill', '/Billing/Bill/Create?billType=SALE', 1),
      (80, 'Sale Register', '/Billing/Bill/Index?billType=SALE', 2),
      (80, 'Sale Return - Credit Note', '/Billing/Bill/Create?billType=SALE_RETURN', 3),
      (90, 'Quick Expense Entry', '/Accounting/Voucher/QuickExpense', 1),
      (90, 'Quick Other Income Entry', '/Accounting/Voucher/QuickIncome', 2),
      (90, 'Money Received', '/Accounting/Voucher/Create?voucherType=RECEIPT', 3),
      (90, 'Money Paid', '/Accounting/Voucher/Create?voucherType=PAYMENT', 4),
      (90, 'Bank Deposit (Cash to Bank)', '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Deposit%20Entry', 5),
      (90, 'Bank Withdrawal (Bank to Cash)', '/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Withdrawal%20Entry', 6),
      (90, 'Adjustment Entry', '/Accounting/Voucher/Create?voucherType=JOURNAL', 7),
      (90, 'Bank Reconciliation', '/Accounting/BankReconciliation/Index', 8),
      (110, 'GSTR-1 Report', '/Reports/Gst/Gstr1', 1),
      (110, 'GSTR-2 Purchase GST', '/Reports/Gst/Gstr2', 2),
      (110, 'GSTR-3B Summary', '/Reports/Gst/Gstr3b', 3),
      (110, 'Day Book', '/Reports/Reports/Index?ReportType=day-book', 4),
      (110, 'Cash Book', '/Reports/Reports/Index?ReportType=cash-book', 5),
      (110, 'Bank Book', '/Reports/Reports/Index?ReportType=bank-book', 6),
      (110, 'Ledger Report', '/Reports/Reports/Index?ReportType=ledger', 7),
      (110, 'Trial Balance', '/Reports/Reports/Index?ReportType=trial-balance', 8),
      (110, 'Profit & Loss', '/Reports/Reports/Index?ReportType=profit-loss', 9),
      (110, 'Balance Sheet', '/Reports/Reports/Index?ReportType=balance-sheet', 10),
      (110, 'Stock Availability Report', '/Reports/StockAvailability/Index', 11),
      (110, 'Sale Entry Report', '/Reports/SaleRegister/Index', 12),
      (110, 'Sales Daily Report', '/Reports/SalesDaily/Index', 13)
)
INSERT INTO tbl_manu (menu_name, menu_api_endpoint, manu_code, menu_upper_code, display_order, islock)
SELECT desired.name, desired.endpoint, NULL, desired.parent_code, desired.display_order, FALSE
  FROM desired
 WHERE EXISTS (SELECT 1 FROM tbl_manu p WHERE p.manu_code = desired.parent_code)
   AND NOT EXISTS (
       SELECT 1 FROM tbl_manu existing
        WHERE existing.menu_upper_code = desired.parent_code
          AND existing.menu_name = desired.name
   );

UPDATE tbl_manu m
   SET menu_api_endpoint = desired.endpoint,
       display_order = desired.display_order,
       islock = FALSE
  FROM (VALUES
      (10, 'Company Info', '/Master/Company/Setup', 1),
      (10, 'Voucher Numbering', '/Admin/CodeSequence/Index', 5),
      (10, 'User Master', '/Master/Users/Index', 6),
      (10, 'Menu Permission', '/Master/Users/MenuPermissions', 8),
      (10, 'Branch Master', '/Admin/Branch/Index', 3),
      (10, 'UserType Master', '/Admin/UserType/Index', 7),
      (10, 'Bank Account', '/Master/Masters/Index?section=bank', 4),
      (20, 'Category', '/Item/Category/Index', 2),
      (20, 'SubCategory', '/Item/SubCategory/Index', 3),
      (20, 'Raw Materials', '/Item/RawMaterial/Index', 5),
      (20, 'Bill of Materials', '/Item/ProductRawMaterial/Index', 6),
      (70, 'Purchase Register', '/Billing/Bill/Index?billType=PURCHASE', 2),
      (80, 'Sales Register', '/Billing/Bill/Index?billType=SALE', 2),
      (110, 'Stock Availability Report', '/Reports/StockAvailability/Index', 11),
      (110, 'Sale Entry Report', '/Reports/SaleRegister/Index', 12),
      (110, 'Sales Daily Report', '/Reports/SalesDaily/Index', 13)
  ) AS desired(parent_code, menu_name, endpoint, display_order)
  JOIN tbl_manu p ON p.manu_code = desired.parent_code
 WHERE m.menu_upper_code = desired.parent_code AND m.menu_name = desired.menu_name;

UPDATE tbl_manu
   SET islock = TRUE, menu_api_endpoint = NULL
 WHERE menu_name IN ('Car Master','Car Trip','Car Expense','Car Loan Master','Car Loan EMI',
                     'Car Profitability','Car Compliance','Department Master',
                     'Designation Master','Employee Registration','Employee Salary',
                     'In Out Time','Salary Generate','Salary Payment','Attendance',
                     'Company Jar Stock','Password Master');

DELETE FROM tbl_manu
 WHERE menu_name='Vendor ICard Print' AND menu_upper_code=50;

INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
SELECT permissions.company_id, permissions.user_id, child.menu_id, permissions.can_view
  FROM tbl_manu child
  JOIN tbl_manu parent ON parent.manu_code = child.menu_upper_code
  JOIN tbl_menupermission permissions
    ON permissions.menu_id = parent.menu_id
 WHERE child.islock = FALSE
ON CONFLICT (company_id, user_id, menu_id) DO NOTHING;

INSERT INTO tbl_user_accesstype_master (
    company_id, user_id, menu_id, can_add, can_update, can_delete, can_export, can_approve
)
SELECT permissions.company_id, permissions.user_id, child.menu_id,
       permissions.can_add, permissions.can_update, permissions.can_delete,
       permissions.can_export, permissions.can_approve
  FROM tbl_manu child
  JOIN tbl_manu parent ON parent.manu_code = child.menu_upper_code
  JOIN tbl_user_accesstype_master permissions
    ON permissions.menu_id = parent.menu_id
 WHERE child.islock = FALSE
ON CONFLICT (company_id, user_id, menu_id) DO NOTHING;

INSERT INTO tbl_user_type_menupermission (
    company_id, user_type_id, menu_id, can_view, can_add, can_update,
    can_delete, can_export, can_approve
)
SELECT permissions.company_id, permissions.user_type_id, child.menu_id,
       permissions.can_view, permissions.can_add, permissions.can_update,
       permissions.can_delete, permissions.can_export, permissions.can_approve
  FROM tbl_manu child
  JOIN tbl_manu parent ON parent.manu_code = child.menu_upper_code
  JOIN tbl_user_type_menupermission permissions
    ON permissions.menu_id = parent.menu_id
 WHERE child.islock = FALSE
ON CONFLICT (company_id, user_type_id, menu_id) DO NOTHING;

COMMIT;
