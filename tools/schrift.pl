# Passt Twemoji Mozilla an Windows an: perl tools/schrift.pl src/EUforia/Assets/Twemoji.Mozilla.ttf
# Zusammengesetzte Emojis wie "Polizist" enthalten das unsichtbare Zeichen U+FE0F. Windows lässt es beim Zeichnen weg,
# die Schrift erwartet es aber und zeigt sonst die Einzelteile. Hier wird es aus den Ligaturen genommen, sonst ändert sich nichts.
use strict; use warnings;
my $file = shift or die "Schriftdatei fehlt\n";
open my $in, '<:raw', $file or die $!; my $d = do { local $/; <$in> }; close $in;
sub n { unpack 'n', substr $d, $_[0], 2 }
sub N { unpack 'N', substr $d, $_[0], 4 }
my %t;
for (0 .. n(4) - 1) { my $e = 12 + 16 * $_; $t{substr $d, $e, 4} = [N($e + 8), N($e + 12), $e] }
my ($cmap, $selector) = ($t{cmap}[0]);
for (0 .. n($cmap + 2) - 1) {
    my $o = $cmap + N($cmap + 8 + 8 * $_);
    next unless n($o) == 12;
    for (0 .. N($o + 12) - 1) { my $p = $o + 16 + 12 * $_; $selector = N($p + 8) + 0xFE0F - N($p) if N($p) <= 0xFE0F && N($p + 4) >= 0xFE0F }
}
defined $selector or die "U+FE0F fehlt\n";
my $g = $t{GSUB}[0]; my $lookups = $g + n($g + 8); my $changed = 0;
for my $i (0 .. n($lookups) - 1) {
    my $lookup = $lookups + n($lookups + 2 + 2 * $i);
    for my $s (0 .. n($lookup + 4) - 1) {
        my ($type, $sub) = (n($lookup), $lookup + n($lookup + 6 + 2 * $s));
        if ($type == 7) { $type = n($sub + 2); $sub += N($sub + 4) }
        next if $type != 4;
        for my $k (0 .. n($sub + 4) - 1) {
            my $set = $sub + n($sub + 6 + 2 * $k);
            my @offsets = map { n($set + 2 + 2 * $_) } 0 .. n($set) - 1;
            for (@offsets) {
                my $l = $set + $_; my $count = n($l + 2);
                my @parts = map { n($l + 4 + 2 * $_) } 0 .. $count - 2;
                my @kept = grep { $_ != $selector } @parts;
                # Nur aus Kombinationen; ein Zeichen samt Zusatz ergäbe sonst eine Ligatur aus einem einzigen Teil.
                next if @kept == @parts || !@kept;
                substr($d, $l + 2, 2 + 2 * @kept) = pack 'n*', @kept + 1, @kept;
                $changed++;
            }
            # Die längste muss zuerst kommen, sonst gewinnt ein Anfangsstück.
            @offsets = sort { n($set + $b + 2) <=> n($set + $a + 2) || $a <=> $b } @offsets;
            substr($d, $set + 2, 2 * @offsets) = pack 'n*', @offsets;
        }
    }
}
sub sum { my $x = shift; $x .= "\0" x (-length($x) % 4); my $s = 0; $s = ($s + $_) & 0xFFFFFFFF for unpack 'N*', $x; $s }
substr($d, $t{head}[0] + 8, 4) = "\0" x 4;
substr($d, $t{GSUB}[2] + 4, 4) = pack 'N', sum(substr $d, $t{GSUB}[0], $t{GSUB}[1]);
substr($d, $t{head}[0] + 8, 4) = pack 'N', (0xB1B0AFBA - sum($d)) & 0xFFFFFFFF;
open my $out, '>:raw', $file or die $!; print $out $d; close $out;
print "$changed Ligaturen angepasst\n";
