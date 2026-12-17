CREATE TABLE "Customers" (
    "Id" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Revision" INTEGER NOT NULL,
    "Number" VARCHAR(30) NOT NULL,
    "Name" VARCHAR(150) NOT NULL,
    "Type" VARCHAR(40) NOT NULL,
    "Email" VARCHAR(200),
    "Phone" VARCHAR(50) NOT NULL,
    "Address" VARCHAR(250) NOT NULL,
    "Status" VARCHAR(40) NOT NULL,
    "Notes" VARCHAR(2000) NOT NULL,
    "CreatedAt" TIMESTAMP NOT NULL,
    CONSTRAINT "PK_Customers" PRIMARY KEY ("Id")
);


CREATE TABLE "Policies" (
    "Id" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Revision" INTEGER NOT NULL,
    "Number" VARCHAR(40) NOT NULL,
    "CustomerId" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Insurer" VARCHAR(120) NOT NULL,
    "Product" VARCHAR(40) NOT NULL,
    "StartDate" TIMESTAMP NOT NULL,
    "RenewalDate" TIMESTAMP NOT NULL,
    "AnnualPremium" DECIMAL(18,2) NOT NULL,
    "CommissionRate" DECIMAL(5,2) NOT NULL,
    "Status" VARCHAR(40) NOT NULL,
    "Notes" VARCHAR(2000) NOT NULL,
    CONSTRAINT "PK_Policies" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Policies_Customers_Customer~" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON UPDATE NO ACTION
);


CREATE TABLE "Tasks" (
    "Id" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Revision" INTEGER NOT NULL,
    "CustomerId" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Title" VARCHAR(150) NOT NULL,
    "Assignee" VARCHAR(100) NOT NULL,
    "DueDate" TIMESTAMP NOT NULL,
    "Priority" VARCHAR(40) NOT NULL,
    "Status" VARCHAR(40) NOT NULL,
    "Notes" VARCHAR(2000) NOT NULL,
    CONSTRAINT "PK_Tasks" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Tasks_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON UPDATE NO ACTION
);


CREATE TABLE "Claims" (
    "Id" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Revision" INTEGER NOT NULL,
    "Number" VARCHAR(40) NOT NULL,
    "PolicyId" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "Title" VARCHAR(160) NOT NULL,
    "LossDate" TIMESTAMP NOT NULL,
    "ReportedDate" TIMESTAMP NOT NULL,
    "EstimatedLoss" DECIMAL(18,2) NOT NULL,
    "PaidAmount" DECIMAL(18,2) NOT NULL,
    "Status" VARCHAR(40) NOT NULL,
    "Notes" VARCHAR(2000) NOT NULL,
    CONSTRAINT "PK_Claims" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Claims_Policies_PolicyId" FOREIGN KEY ("PolicyId") REFERENCES "Policies" ("Id") ON UPDATE NO ACTION
);


CREATE TABLE "DocumentLinks" (
    "DocumentId" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "CustomerId" CHAR(16) CHARACTER SET OCTETS NOT NULL,
    "PolicyId" CHAR(16) CHARACTER SET OCTETS,
    "ClaimId" CHAR(16) CHARACTER SET OCTETS,
    CONSTRAINT "PK_DocumentLinks" PRIMARY KEY ("DocumentId"),
    CONSTRAINT "FK_DocumentLinks_Claims_ClaimId" FOREIGN KEY ("ClaimId") REFERENCES "Claims" ("Id") ON UPDATE NO ACTION,
    CONSTRAINT "FK_DocumentLinks_Customers_Cus~" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON UPDATE NO ACTION,
    CONSTRAINT "FK_DocumentLinks_Policies_Poli~" FOREIGN KEY ("PolicyId") REFERENCES "Policies" ("Id") ON UPDATE NO ACTION
);


CREATE UNIQUE INDEX "IX_Claims_Number" ON "Claims" ("Number");


CREATE INDEX "IX_Claims_PolicyId" ON "Claims" ("PolicyId");


CREATE UNIQUE INDEX "IX_Customers_Number" ON "Customers" ("Number");


CREATE INDEX "IX_DocumentLinks_ClaimId" ON "DocumentLinks" ("ClaimId");


CREATE INDEX "IX_DocumentLinks_CustomerId" ON "DocumentLinks" ("CustomerId");


CREATE INDEX "IX_DocumentLinks_PolicyId" ON "DocumentLinks" ("PolicyId");


CREATE INDEX "IX_Policies_CustomerId" ON "Policies" ("CustomerId");


CREATE UNIQUE INDEX "IX_Policies_Number" ON "Policies" ("Number");


CREATE INDEX "IX_Tasks_CustomerId" ON "Tasks" ("CustomerId");


