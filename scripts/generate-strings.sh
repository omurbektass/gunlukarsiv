#!/usr/bin/env bash
# src/GunlukArsiv/Resources/strings.tsv dosyasından (anahtar<TAB>Türkçe<TAB>İngilizce)
# Strings.tr.xaml ve Strings.en.xaml sözlüklerini üretir. Git Bash veya Linux/macOS'ta çalışır.
set -euo pipefail
cd "$(dirname "$0")/../src/GunlukArsiv/Resources"
gen() {
  local col=$1 out=$2
  {
    echo '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"'
    echo '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"'
    echo '                    xmlns:sys="clr-namespace:System;assembly=System.Runtime">'
    echo "    <!-- Bu dosya Resources/strings.tsv dosyasından scripts/generate-strings.sh ile üretilir. -->"
    awk -F'\t' -v c="$col" '{ v=$c; gsub(/&/,"\\&amp;",v); gsub(/</,"\\&lt;",v); gsub(/>/,"\\&gt;",v); printf "    <sys:String x:Key=\"%s\">%s</sys:String>\n", $1, v }' strings.tsv
    echo '</ResourceDictionary>'
  } > "$out"
}
gen 2 Strings.tr.xaml
gen 3 Strings.en.xaml
echo "Strings.tr.xaml ve Strings.en.xaml güncellendi."
