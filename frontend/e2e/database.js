// "Database" and its short form "DB", as Npgsql reads them.
const DATABASE_SETTING = /(?:^|;)\s*(?:database|db)\s*=\s*([^;]*)/gi;

/**
 * True when every database named in the connection string ends with "_e2e". A run starts by dropping
 * the database, so nothing else may pass. All settings are checked because Npgsql uses the last one.
 */
export function isDisposableDatabase(connectionString) {
  const names = Array.from(connectionString.matchAll(DATABASE_SETTING), ([, name]) => name.trim());
  return names.length > 0 && names.every((name) => name.endsWith("_e2e"));
}
