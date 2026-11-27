-- Automatically create the dedicated integration-test database on first startup.
SELECT 'CREATE DATABASE qtkd_test'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'qtkd_test')\gexec
