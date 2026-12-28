# Erzeugt src/EUforia.Core/Emojis.txt aus den Listen des Unicode-Konsortiums.
# Aufruf: perl tools/emojis.pl <Ordner> > src/EUforia.Core/Emojis.txt
# Im Ordner: emoji-test.txt (unicode.org/Public/emoji/latest) und aus unicode-org/cldr-json je Sprache (pl, de, en)
# a-<sprache>.json (cldr-annotations-full) und d-<sprache>.json (cldr-annotations-derived-full).
use strict; use warnings; use utf8; use JSON::PP;
binmode STDOUT, ':raw:encoding(UTF-8)';
my $dir = shift or die "Ordner fehlt\n";
# Neuere kennt noch nicht jedes Windows und nicht jedes Telefon.
my $newest = 15.0;
my @languages = qw(pl de en);
my %names;
for my $l (@languages) {
    for my $kind (qw(d a)) {
        open my $f, '<:raw', "$dir/$kind-$l.json" or die $!;
        my $json = decode_json(do { local $/; <$f> });
        my ($root) = values %$json;
        my $list = $root->{annotations};
        $names{$l}{$_} = $list->{$_} for keys %$list;
    }
}
my (@groups, %light);
open my $f, '<:encoding(UTF-8)', "$dir/emoji-test.txt" or die $!;
while (<$f>) {
    if (/^# group: (.+?)\s*$/) { push @groups, [] unless $1 eq 'Component'; next }
    next unless /^([0-9A-F ]+?)\s*; fully-qualified\s*#\s*\S+ E([\d.]+) /;
    my ($text, $version) = (join('', map { chr hex } split / /, $1), $2);
    next if $version > $newest;
    my $plain = $text;
    if ($plain =~ s/[\x{1F3FB}-\x{1F3FF}]//g) {
        $plain =~ s/\x{FE0F}//g;
        $light{$plain} = $text unless $text =~ /[\x{1F3FC}-\x{1F3FF}]/;
        next;
    }
    push @{$groups[-1]}, $text;
}
print "# Aus emoji-test.txt und CLDR, erzeugt mit tools/emojis.pl. (C) Unicode, Inc., https://www.unicode.org/license.txt\n";
for my $group (@groups) {
    print "#\n";
    for my $text (@$group) {
        (my $plain = $text) =~ s/\x{FE0F}//g;
        my @fields = ($text, $light{$plain} // '');
        for my $l (@languages) {
            my $entry = $names{$l}{$plain} // $names{$l}{$text};
            warn "ohne Namen ($l): $plain\n" unless $entry;
            my $name = $entry->{tts}[0] // '';
            my %seen = (lc $name => 1);
            push @fields, join '|', $name, grep { !$seen{lc $_}++ } @{$entry->{default} // []};
        }
        print join("\t", @fields), "\n";
    }
}
