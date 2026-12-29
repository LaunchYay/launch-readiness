"""The rule: Setup, Services, HTTP, TCP, email, Launch readiness of a web page."""
from cmk.rulesets.v1 import Help, Title
from cmk.rulesets.v1.form_specs import (
    BooleanChoice,
    DefaultValue,
    DictElement,
    Dictionary,
    Integer,
    List,
    String,
    validators,
)
from cmk.rulesets.v1.rule_specs import ActiveCheck, Topic


def _names(title, help_text):
    return List(
        title=Title(title),
        help_text=Help(help_text),
        element_template=String(custom_validate=(validators.LengthInRange(1, 60),), prefill=DefaultValue("own links")),
    )


def _form():
    return Dictionary(
        help_text=Help(
            "Warns when a public page loses what visitors and search engines need: a noindex or a robots.txt that "
            "slipped in with a release, a share picture that is gone, an own link that leads to an error. "
            "It only reads. Each run opens the page, its share picture, robots.txt and some of its links, "
            "so set the check interval to an hour."
        ),
        elements={
            "url": DictElement(
                required=True,
                parameter_form=String(
                    title=Title("Address of the page"),
                    custom_validate=(validators.LengthInRange(1, None),),
                    macro_support=True,
                ),
            ),
            "name": DictElement(
                parameter_form=String(
                    title=Title("Name of the service"),
                    help_text=Help("It is put behind Launch readiness. Without it: the address."),
                    custom_validate=(validators.LengthInRange(1, 100),),
                    macro_support=True,
                ),
            ),
            "links": DictElement(
                parameter_form=Integer(
                    title=Title("Open at most so many own links"),
                    prefill=DefaultValue(10),
                    custom_validate=(validators.NumberInRange(0, 100),),
                ),
            ),
            "critical": DictElement(
                parameter_form=_names(
                    "What is critical",
                    "Names of points as the check writes them. Without it: page opens, open to search engines, robots.txt.",
                ),
            ),
            "ignore": DictElement(
                parameter_form=_names("What to leave out", "Names of points as the check writes them, such as own links."),
            ),
            "look": DictElement(
                parameter_form=BooleanChoice(title=Title("Warn also of what is only worth a look")),
            ),
        },
    )


rule_spec_active_check_launch_readiness = ActiveCheck(
    title=Title("Launch readiness of a web page"),
    topic=Topic.NETWORKING,
    parameter_form=_form,
    name="launch_readiness",
)
