package readiness_test

import (
	"context"
	"fmt"

	readiness "github.com/LaunchYay/launch-readiness/go"
)

func ExampleChecker_Check() {
	r := new(readiness.Checker).Check(context.Background(), "http://localhost:3000")
	for _, f := range r.Findings {
		if f.Level == readiness.Mend {
			fmt.Println(f.Check+":", f.Found)
		}
	}
}
