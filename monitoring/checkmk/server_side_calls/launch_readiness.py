"""From a rule to the command line of the check."""
from cmk.server_side_calls.v1 import ActiveCheckCommand, ActiveCheckConfig, noop_parser, replace_macros


def commands(params, host_config):
    url = replace_macros(params["url"], host_config.macros)
    args = ["-u", url]
    if "links" in params:
        args += ["-l", str(params["links"])]
    if "critical" in params:
        args += ["-c", ",".join(params["critical"])]
    if params.get("ignore"):
        args += ["-i", ",".join(params["ignore"])]
    if params.get("look"):
        args.append("--look")
    name = replace_macros(params["name"], host_config.macros) if params.get("name") else url
    yield ActiveCheckCommand(service_description=f"Launch readiness {name}", command_arguments=args)


active_check_launch_readiness = ActiveCheckConfig(
    name="launch_readiness",
    parameter_parser=noop_parser,
    commands_function=commands,
)
