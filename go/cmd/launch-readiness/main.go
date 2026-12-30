// Command launch-readiness looks at a home page the way a stranger, a chat app
// and a search engine get it, and says what to mend before you launch.
//
//	launch-readiness [-json] [-links N] ADDRESS
//
// ADDRESS may be a local one, such as http://localhost:3000. It ends with 0 when
// there is nothing to mend, 1 when there is and 2 when the page couldn't be read,
// so a build can stop on it.
//
// The same check in a browser, without an account: https://launchyay.com/check
package main

import (
	"context"
	"encoding/json"
	"flag"
	"fmt"
	"os"
	"os/signal"

	readiness "github.com/LaunchYay/launch-readiness/go"
)

func main() {
	asJSON := flag.Bool("json", false, "print JSON")
	links := flag.Int("links", 25, "open at most this many of the page's own links")
	version := flag.Bool("version", false, "print the version")
	flag.Usage = func() {
		fmt.Fprintln(flag.CommandLine.Output(), "launch-readiness [-json] [-links N] ADDRESS")
		flag.PrintDefaults()
	}
	flag.Parse()
	if *version {
		fmt.Println("launch-readiness", readiness.Version)
		return
	}
	if flag.NArg() != 1 {
		flag.Usage()
		os.Exit(2)
	}
	if *links == 0 {
		*links = -1 // none: 0 stands for the usual number in the package
	}
	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt)
	defer stop()
	r := (&readiness.Checker{Links: *links}).Check(ctx, flag.Arg(0))
	if *asJSON {
		e := json.NewEncoder(os.Stdout)
		e.SetIndent("", "  ")
		e.SetEscapeHTML(false)
		_ = e.Encode(r)
	} else {
		fmt.Print(r)
	}
	switch {
	case !r.Read:
		os.Exit(2)
	case !r.Ready():
		os.Exit(1)
	}
}
