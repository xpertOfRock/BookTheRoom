import {
  FaBreadSlice,
  FaCoffee,
  FaConciergeBell,
  FaDumbbell,
  FaGlassMartiniAlt,
  FaInfinity,
  FaParking,
  FaPaw,
  FaShuttleVan,
  FaSnowflake,
  FaSpa,
  FaSwimmingPool,
  FaUtensils,
  FaWifi,
} from "react-icons/fa";
import i18n from "../i18n";

// Keys are the names of HotelService on the backend; the order is the order of the filter.
// The names are in the "services" section of the translations.
export const HOTEL_SERVICES = {
  FreeWifi: FaWifi,
  AirConditioning: FaSnowflake,
  Pool: FaSwimmingPool,
  Parking: FaParking,
  Breakfast: FaCoffee,
  HalfBoard: FaBreadSlice,
  AllInclusive: FaInfinity,
  Minibar: FaGlassMartiniAlt,
  PetsAllowed: FaPaw,
  AirportShuttle: FaShuttleVan,
  Spa: FaSpa,
  FitnessCenter: FaDumbbell,
  Restaurant: FaUtensils,
  RoomService: FaConciergeBell,
};

export const HOTEL_SERVICE_TYPES = Object.keys(HOTEL_SERVICES);

// An unknown type (a newer backend) is still shown, just without a nice label.
export const serviceInfo = (type) => ({
  label: i18n.t(`services.${type}`, { defaultValue: type }),
  icon: HOTEL_SERVICES[type] ?? FaConciergeBell,
});

// Must match Service.PriceForStay on the backend: a paid facility is charged per night, the airport shuttle once per stay.
export const chargedOncePerStay = (type) => type === "AirportShuttle";

export const servicePriceForStay = (type, price, nights) => Number(price) * (chargedOncePerStay(type) ? 1 : nights);

/** "night" / "stay" in the site's language. */
export const priceUnit = (type) => i18n.t(chargedOncePerStay(type) ? "services.unitStay" : "services.unitNight");

export const formatServicePrice = (price, type) =>
  Number(price) > 0 ? `+$${Number(price)} / ${priceUnit(type)}` : i18n.t("services.included");
