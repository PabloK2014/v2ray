import sqlite3

db_path = r'E:\code\v2rayN-7.22.7\v2rayN\v2rayN.Desktop\bin\Debug\net10.0\guiConfigs\guiNDB.db'
conn = sqlite3.connect(db_path)

print("Columns:", [d[0] for d in conn.execute('SELECT * FROM ProfileItem LIMIT 1').description])

query = 'SELECT * FROM ProfileItem WHERE indexId="5609348819086050028"'
for row in conn.execute(query):
    print(row)

conn.close()
