# Watch it all the time

`check_launch_readiness.py` is the same check as a plugin for Nagios, Icinga, Checkmk and everything else that reads Nagios plugins. A page can be fine on the day you launch it and lose something weeks later: a release brings a `noindex` along from the test server, a `robots.txt` shuts Google out, the share picture moves, a page you link to is gone. Nobody sees that on the page itself.

```
LAUNCH READINESS OK - https://example.com is ready | time=1.18s;;;0 mend=0;;;0 look=1;;;0
LAUNCH READINESS CRITICAL - open to search engines: noindex is set | time=1.02s;;;0 mend=1;;;0 look=0;;;0
```

| State | When |
|---|---|
| OK | Nothing to mend |
| WARNING | Something to mend: no share picture, a broken own link, no title, hardly any text without scripts |
| CRITICAL | The page is gone, or search engines are kept out |
| UNKNOWN | The page couldn't be read from there, which says nothing about it |

The lines below the first say what was found for each point.

## Put it in place

It needs Python 3.8 or later and nothing else. Two files go in your plugin folder:

```bash
cd /usr/lib/nagios/plugins   # or where yours are
B=https://raw.githubusercontent.com/LaunchYay/launch-readiness/main
curl -fsSO $B/check_page.py -fsSO $B/monitoring/check_launch_readiness.py
chmod +x check_launch_readiness.py
./check_launch_readiness.py -u https://example.com
```

| Option | What it does |
|---|---|
| `-u`, `--url` | The page |
| `-l`, `--links` | Open at most so many own links (10). 0 opens none |
| `-c`, `--critical` | Which points are CRITICAL and not WARNING. Without it: `page opens,open to search engines,robots.txt` |
| `-i`, `--ignore` | Points to leave out, such as `own links,share picture` |
| `--look` | Warn also of what is only worth a look |

Once an hour is often enough: each run opens the page, its share picture, `robots.txt` and up to ten of its links. Give it 60 seconds.

## Nagios

```
define command {
    command_name  check_launch_readiness
    command_line  $USER1$/check_launch_readiness.py -u $ARG1$
}
define service {
    use                  generic-service
    host_name            localhost
    service_description  Launch readiness
    check_command        check_launch_readiness!https://example.com
    check_interval       60
}
```

Raise `service_check_timeout` in `nagios.cfg` when it stands under 60.

## Icinga

```
object CheckCommand "launch_readiness" {
  command = [ PluginDir + "/check_launch_readiness.py" ]
  timeout = 1m
  arguments = {
    "-u" = { value = "$launch_url$", required = true }
    "-l" = "$launch_links$"
    "-c" = "$launch_critical$"
    "-i" = "$launch_ignore$"
  }
}
apply Service "launch readiness" {
  check_command = "launch_readiness"
  check_interval = 1h
  vars.launch_url = host.vars.launch_url
  assign where host.vars.launch_url
}
```

## Checkmk

Take `launch_readiness-1.0.0.mkp` from the [releases](https://github.com/LaunchYay/launch-readiness/releases) and upload it under Setup, Extension packages. It brings a rule, **Launch readiness of a web page**. For Checkmk 2.3, 2.4 and 2.5. The package is there under GPL v2, as Checkmk asks; the files here are MIT.

It only reads, and tells nobody what it finds. Tried in Nagios 4, Icinga 2 and three versions of Checkmk themselves: [monitoring.yml](../.github/workflows/monitoring.yml). To look at a page once, by hand: [launchyay.com/check](https://launchyay.com/check).
