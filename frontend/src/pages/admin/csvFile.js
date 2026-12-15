// Mirrors CsvImport.MaxBytes in backend/Services/Csv/CsvImport.cs.
export const MAX_CSV_BYTES = 1024 * 1024;

/** Why this file cannot be imported, checked before it is uploaded; undefined when it can. */
export function csvFileError(file) {
  if (!file) {
    return "Choose a CSV file.";
  }
  if (!file.name.toLowerCase().endsWith(".csv")) {
    return "Only .csv files can be imported.";
  }
  return file.size > MAX_CSV_BYTES ? "The file must be at most 1 MB." : undefined;
}
