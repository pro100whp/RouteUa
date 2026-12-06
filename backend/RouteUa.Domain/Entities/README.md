# Entities

Сутності предметної області — класи таблиць БД (`Order`, `Courier`, `Address`…) і уявлень (`Vw…`, лише для читання). Згенеровані scaffold-ом EF Core з `database/schema.sql`: без EF-атрибутів, уся конфігурація — в `Infrastructure/Persistence/AppDbContext.cs`.
