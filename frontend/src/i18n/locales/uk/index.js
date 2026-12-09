import merge from "../merge";
import nav from "./nav.json";
import home from "./home.json";
import auth from "./auth.json";
import listing from "./listing.json";
import hotels from "./hotels.json";
import apartments from "./apartments.json";
import social from "./social.json";
import checkout from "./checkout.json";
import profile from "./profile.json";
import help from "./help.json";
import countries from "./countries.json";
import admin from "./admin.json";
import places from "./places.json";

export default merge(nav, home, auth, listing, hotels, apartments, social, checkout, profile, help, countries, admin, places);
