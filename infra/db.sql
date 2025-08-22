CREATE TABLE Products (
    ProductID INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(50) NOT NULL,
    Description NVARCHAR(255) NULL,
    Price DECIMAL(10,2) NOT NULL,
    ImageUrl NVARCHAR(255) NULL
);

INSERT INTO Products (Name, Description, Price, ImageUrl) VALUES
('Azure Mug', 'Blue mug with Azure logo', 9.99, ''),
('DevOps T-Shirt', 'Cotton tee for DevOps fans', 19.99, ''),
('Cloud Stickers', 'Pack of cloud stickers', 4.99, '');
