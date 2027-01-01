Sample files for Moza CSVBatch

sample-a.csv and sample-b.csv demonstrate merging by header name:
the files share the id and code columns but in different orders, and
sample-b.csv adds an "extra" column. The app's "Load samples" button
loads the same data without these files.

Try: merge (union), trim spaces, remove empty rows, whole-row dedupe.
Expected result: 4 data rows, columns id,name,code,qty,extra.
