$file = "eval/results/20261215-102155_rows-1200-o200-hdr_hybrid_k12.json"

$bad = @(
    "q03",
    "q07",
    "q13",
    "q15",
    "q19"
)
$good = @(
    "q01",
    "q02",
    "q04",
    "q05",
    "q06",
    "q08",
    "q09",
    "q10",
    "q11",
    "q12",
    "q14",
    "q16",
    "q17",
    "q18",
    "q20",
    "q21",
    "q22",
    "q23",
    "q24",
    "q25",
    "q26",
    "q27",
    "q28",
    "q29",
    "q30"
)

$run = Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json
$judge = @{}; $run.results | ForEach-Object { $judge[$_.id] = $_.judge.verdict }
$missed   = @($bad  | Where-Object { $judge[$_] -eq "correct" })
$rejected = @($good | Where-Object { $judge[$_] -ne "correct" })
"TPR = $($bad.Count - $missed.Count) / $($bad.Count)    missed: $missed"
"TNR = $($good.Count - $rejected.Count) / $($good.Count)    rejected: $rejected"